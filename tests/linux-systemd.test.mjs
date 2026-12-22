// Traces to: L2-031 AC2, L2-041 AC1 (Linux: systemd user unit)
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync, spawnSync } from 'node:child_process';
import { mkdtempSync, mkdirSync, writeFileSync, readFileSync, existsSync } from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const lib = path.join(repoRoot, 'installer/linux/lib.sh');
const installer = path.join(repoRoot, 'installer/linux/install.sh');
// Paths go to bash with forward slashes, which Git Bash on Windows and bash elsewhere both read.
const posix = (p) => p.replaceAll('\\', '/');
// In PATH a drive colon would split the entry: Git Bash wants /c/... there.
const pathEntry = (p) => posix(p).replace(/^([A-Za-z]):/, (_, d) => `/${d.toLowerCase()}`);

const render = (...args) =>
  execFileSync('bash', ['-c', 'source "$0"; render_tutti_unit "$@"', posix(lib), ...args], { encoding: 'utf8' });

/** A home folder, a published app with a Tutti.Node executable, and a fake systemctl that logs its calls. */
function sandbox(isActive = 'active') {
  const root = mkdtempSync(path.join(os.tmpdir(), 'tutti-systemd-'));
  const bin = path.join(root, 'bin');
  const app = path.join(root, 'app');
  mkdirSync(bin);
  mkdirSync(app);
  writeFileSync(path.join(app, 'Tutti.Node'), '#!/bin/sh\nexit 0\n', { mode: 0o755 });
  writeFileSync(path.join(bin, 'systemctl'),
    `#!/bin/sh\necho "$*" >> "${posix(path.join(root, 'calls.log'))}"\n[ "$2" = "is-active" ] && echo ${isActive}\nexit 0\n`, { mode: 0o755 });
  if (process.platform === 'win32') {
    // Git Bash may have no group mapping for a Windows account.
    writeFileSync(path.join(bin, 'id'), `#!/bin/sh
case "$1" in
  -un) echo tester ;;
  -gn) echo testers ;;
  *) exec /usr/bin/id "$@" ;;
esac
`, { mode: 0o755 });
  }
  const env = { ...process.env, HOME: posix(root), XDG_CONFIG_HOME: posix(path.join(root, 'config')), XDG_DATA_HOME: posix(path.join(root, 'data')), TUTTI_ACTIVE_TIMEOUT: '1', TUTTI_ALLOW_SUDO: '0', TUTTI_HOSTS_FILE: posix(path.join(root, 'hosts')), TUTTI_SYSTEMD_DIR: posix(path.join(root, 'systemd')), TUTTI_CA_TRUST_DIR: posix(path.join(root, 'ca')) };
  // Git Bash would otherwise turn OpenSSL's /CN= subject into a drive path.
  if (process.platform === 'win32') env.MSYS2_ARG_CONV_EXCL = '/CN=';
  const run = (script, args = []) => spawnSync('bash', ['-c', `export PATH="${pathEntry(bin)}:$PATH"; ${script}`, ...args], { env, encoding: 'utf8' });
  const calls = () => (existsSync(path.join(root, 'calls.log')) ? readFileSync(path.join(root, 'calls.log'), 'utf8').trim().split('\n') : []);
  const unit = path.join(root, 'config', 'systemd', 'user', 'tutti-node.service');
  return { root, app, run, calls, unit };
}

// L2-041 AC1
test('the unit restarts the node within 10 s of a crash and gives a graceful stop time to finish', () => {
  const unit = render('/home/ada/.local/lib/tutti-node', '/usr/bin:/home/ada/.local/bin');
  assert.match(unit, /^Restart=always$/m);
  const restartSec = Number(/^RestartSec=(\d+)$/m.exec(unit)[1]);
  assert.ok(restartSec <= 8, `RestartSec=${restartSec} leaves time to start within 10 s`);
  assert.match(unit, /^KillMode=mixed$/m);
  assert.match(unit, /^KillSignal=SIGTERM$/m);
  assert.ok(Number(/^TimeoutStopSec=(\d+)$/m.exec(unit)[1]) >= 50, 'the 30 s grace period plus 20 s');
});

// L2-031 AC2 and AC3
test('the unit runs the published node in the user session with the installing shell PATH', () => {
  const unit = render('/home/ada/.local/lib/tutti-node', '/usr/bin:/home/ada/.local/bin');
  assert.match(unit, /^ExecStart="\/home\/ada\/\.local\/lib\/tutti-node\/Tutti\.Node"$/m);
  assert.match(unit, /^WorkingDirectory=\/home\/ada\/\.local\/lib\/tutti-node$/m, 'systemd refuses quotes here');
  assert.match(unit, /^Environment="PATH=\/usr\/bin:\/home\/ada\/\.local\/bin"$/m);
  assert.match(unit, /^WantedBy=default\.target$/m);
  assert.doesNotMatch(unit, /^User=/m, 'a user unit runs as the signed-in user');
});

test('paths are quoted for systemd', () => {
  const unit = render('/home/ada/My "Apps"/100%', '/usr/bin');
  assert.match(unit, /^ExecStart="\/home\/ada\/My \\"Apps\\"\/100%%\/Tutti\.Node"$/m);
  assert.match(unit, /^WorkingDirectory=\/home\/ada\/My "Apps"\/100%%$/m);
});

// L2-031 AC2
test('install writes the unit, enables and starts it, and waits until it is active', () => {
  const s = sandbox();
  const result = s.run('source "$0"; install_tutti_unit "$1"', [posix(lib), posix(s.app)]);
  assert.equal(result.status, 0, result.stderr);
  assert.match(readFileSync(s.unit, 'utf8'), /^Restart=always$/m);
  assert.deepEqual(s.calls(), ['--user daemon-reload', '--user enable tutti-node.service', '--user restart tutti-node.service', '--user is-active tutti-node.service']);
  assert.match(result.stdout, /tutti-node is active/);
});

test('install fails, naming the journal, when the unit does not become active', () => {
  const s = sandbox('activating');
  const result = s.run('source "$0"; install_tutti_unit "$1"', [posix(lib), posix(s.app)]);
  assert.notEqual(result.status, 0);
  assert.match(result.stderr, /journalctl --user -u tutti-node\.service/);
});

test('install refuses a folder without the node', () => {
  const s = sandbox();
  const result = s.run('source "$0"; install_tutti_unit "$1"', [posix(lib), posix(path.join(s.root, 'empty'))]);
  assert.notEqual(result.status, 0);
  assert.match(result.stderr, /No Tutti\.Node executable/);
  assert.deepEqual(s.calls(), []);
});

test('install.sh --app installs and --uninstall removes the unit but keeps the data', () => {
  const s = sandbox();
  const installed = s.run('bash "$0" --app "$1"', [posix(installer), posix(s.app)]);
  assert.equal(installed.status, 0, installed.stderr);
  assert.ok(existsSync(s.unit));

  const removed = s.run('bash "$0" --uninstall', [posix(installer)]);
  assert.equal(removed.status, 0, removed.stderr);
  assert.ok(!existsSync(s.unit));
  assert.deepEqual(s.calls().slice(-2), ['--user disable --now tutti-node.service', '--user daemon-reload']);
  assert.match(removed.stdout, /Your data stays in/);
});

test('install scripts are committed as executable', () => {
  for (const file of ['installer/linux/install.sh', 'installer/linux/lib.sh']) {
    const mode = execFileSync('git', ['ls-files', '-s', file], { cwd: repoRoot, encoding: 'utf8' }).split(' ')[0];
    assert.equal(mode, '100755', `${file} is committed as executable`);
  }
});
