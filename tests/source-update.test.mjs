// Traces to: L2-320
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync, spawnSync } from 'node:child_process';
import { mkdtempSync, mkdirSync, writeFileSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const root = fileURLToPath(new URL('../', import.meta.url));
const project = path.join(root, 'backend/src/Tutti.Cli');

test('clean main fast-forwards, retries a failed forced deployment and skips unchanged or unsafe work', t => {
  const dir = mkdtempSync(path.join(tmpdir(), 'tutti watch '));
  t.after(() => rmSync(dir, { recursive: true, force: true }));
  const origin = path.join(dir, 'origin'), repo = path.join(dir, 'checkout');
  const env = { ...process.env, GIT_CONFIG_GLOBAL: path.join(dir, 'empty'), GIT_CONFIG_NOSYSTEM: '1' };
  const git = (cwd, ...args) => execFileSync('git', ['-c', 'user.name=Test', '-c', 'user.email=test@example.org', ...args],
    { cwd, env, encoding: 'utf8' }).trim();
  git(dir, 'init', '-b', 'main', origin);
  const script = process.platform === 'win32' ? 'installer/windows/install.ps1'
    : process.platform === 'darwin' ? 'scripts/deploy-local' : 'installer/linux/install.sh';
  mkdirSync(path.dirname(path.join(origin, script)), { recursive: true });
  writeFileSync(path.join(origin, script), process.platform === 'win32'
    ? "Add-Content .git/calls $args[0] -Encoding ascii\nif (!(Test-Path .git/ready)) { exit 1 }"
    : 'echo "$1" >> .git/calls\ntest -f .git/ready\n');
  git(origin, 'add', '.');
  git(origin, 'commit', '-m', 'initial');
  git(dir, 'clone', '-q', origin, repo);
  git(origin, 'commit', '--allow-empty', '-m', 'upgrade');
  execFileSync('dotnet', ['build', project, '--nologo', '-o', path.join(dir, 'bin')], { cwd: root });
  const check = (...args) => spawnSync('dotnet', [path.join(dir, 'bin/tutti.dll'), 'update-check', ...args],
    { cwd: repo, env, encoding: 'utf8' });
  const head = cwd => git(cwd, 'rev-parse', 'HEAD');
  const previous = head(repo);
  writeFileSync(path.join(repo, 'draft'), 'keep');
  check();
  assert.equal(head(repo), previous);
  rmSync(path.join(repo, 'draft'));
  git(repo, 'switch', '-qc', 'topic');
  check();
  assert.equal(head(repo), previous);
  git(repo, 'switch', '-q', 'main');
  const failed = check();
  assert.equal(head(repo), head(origin), failed.stderr);
  assert.equal(failed.status, 1);
  writeFileSync(path.join(repo, '.git/ready'), '');
  assert.equal(check().status, 0);
  const skipped = check();
  assert.equal(skipped.status, 0);
  assert.match(skipped.stdout, /Already deployed/);
  assert.ok(skipped.stdout.includes(head(repo)));
  writeFileSync(path.join(repo, 'draft'), 'keep');
  assert.equal(check('--force').status, 1);
  rmSync(path.join(repo, 'draft'));
  assert.equal(check('--force').status, 0);
  git(repo, 'commit', '--allow-empty', '-m', 'local');
  git(origin, 'commit', '--allow-empty', '-m', 'remote');
  const local = head(repo);
  check();
  assert.equal(head(repo), local);
  const force = process.platform === 'win32' ? '-Force' : '--force';
  assert.deepEqual(readFileSync(path.join(repo, '.git/calls'), 'utf8').trim().split(/\r?\n/), [force, force, force]);
});

test('source installers register independent recurring checks and uninstall them', () => {
  const read = file => readFileSync(path.join(root, 'installer', file), 'utf8');
  assert.match(read('macos/install.sh'), /install_source_watch/);
  assert.match(read('macos/launchd.sh'), /StartInterval<\/key>\s*<integer>60<\/integer>/);
  assert.match(read('macos/uninstall.sh'), /bootout_agent "to.tutti.source-watch"/);
  assert.match(read('linux/install.sh'), /install_source_watch/);
  assert.match(read('linux/lib.sh'), /OnUnitInactiveSec=60s/);
  assert.match(read('linux/install.sh'), /disable --now tutti-source-watch.timer/);
  assert.match(read('windows/install.ps1'), /Install-TuttiSourceWatch/);
  assert.match(read('windows/lib.ps1'), /RepetitionInterval \(New-TimeSpan -Minutes 1\)/);
  assert.match(read('windows/install.ps1'), /Unregister-ScheduledTask -TaskName 'Tutti Source Watch'/);
});

test('Unix schedulers launch the installed command in the clone with the selected gateway settings',
  { skip: process.platform === 'win32' }, t => {
    const dir = mkdtempSync(path.join(tmpdir(), 'watch schedules '));
    t.after(() => rmSync(dir, { recursive: true, force: true }));
    const run = code => execFileSync('bash', ['-eu', '-c', code], { cwd: root, env: {
      ...process.env, HOME: dir, XDG_CONFIG_HOME: dir, repo: dir, app: dir, agents: dir,
      logs: dir, bin: dir, path: '/bin', port: '7700', host: '', uid: '42'
    } });
    run('source installer/macos/launchd.sh; launchctl() { return 1; }; bootstrap_agent() { :; }; install_source_watch');
    const plist = readFileSync(path.join(dir, 'to.tutti.source-watch.plist'), 'utf8');
    assert.ok(plist.includes('<string>' + dir + '/tutti</string><string>update-check</string>'));
    assert.ok(plist.includes('<key>WorkingDirectory</key><string>' + dir + '</string>'));
    assert.ok(plist.includes('<key>TUTTI_WATCH_HOST</key><string>-</string>'));
    mkdirSync(path.join(dir, 'systemd/user'), { recursive: true });
    run('source installer/linux/lib.sh; systemctl() { :; }; install_source_watch');
    const unit = readFileSync(path.join(dir, 'systemd/user/tutti-source-watch.service'), 'utf8');
    assert.ok(unit.includes('WorkingDirectory=' + dir));
    assert.ok(unit.includes('ExecStart="' + dir + '/tutti" update-check'));
    assert.ok(unit.includes('TUTTI_WATCH_HOST=-'));
  });
