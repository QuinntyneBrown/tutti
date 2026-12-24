// Traces to: L2-279
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { spawn, spawnSync } from 'node:child_process';
import { chmodSync, cpSync, existsSync, mkdirSync, mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const posixOnly = { skip: process.platform === 'win32' && 'needs /bin/bash' };
const pwsh = spawnSync('pwsh', ['-NoProfile', '-Command', 'exit 0']).status === 0;
const wait = (ms) => new Promise((r) => setTimeout(r, ms));
const read = (file) => (existsSync(file) ? readFileSync(file, 'utf8') : '');

async function until(condition, what) {
  for (let i = 0; i < 400; i++, await wait(25)) if (condition()) return;
  assert.fail(`timed out: ${typeof what === 'function' ? what() : what}`);
}

/** A data folder with a running node: this test process answers the request with `jobs` left. */
function runningNode(t, data) {
  const dir = path.join(data, 'update');
  mkdirSync(dir, { recursive: true });
  writeFileSync(path.join(dir, 'node'), `${process.pid}\n`);
  const node = { jobs: 1, dir, requests: new Set() };
  const timer = setInterval(() => {
    const [verb, version] = read(path.join(dir, 'request')).trim().split(/\s+/);
    if (verb) node.requests.add(verb === 'drain' ? `drain ${version}` : verb);
    if (verb === 'drain') writeFileSync(path.join(dir, 'status'), `${version} ${node.jobs}\n`);
  }, 20);
  t.after(() => clearInterval(timer));
  return node;
}

function start(command, args, options) {
  const child = spawn(command, args, { ...options, stdio: ['ignore', 'pipe', 'pipe'] });
  const run = { output: '', code: null };
  child.stdout.on('data', (d) => (run.output += d));
  child.stderr.on('data', (d) => (run.output += d));
  child.on('close', (code) => (run.code = code));
  return run;
}

/** The macOS installer and deploy-local in a copy of the checkout, with stubbed tools that log what they do. */
function mac(t, env = {}) {
  const home = mkdtempSync(path.join(os.tmpdir(), 'tutti-drain-'));
  const repo = path.join(home, 'repo');
  for (const dir of ['installer', 'scripts']) cpSync(path.join(repoRoot, dir), path.join(repo, dir), { recursive: true });
  mkdirSync(path.join(repo, 'frontend'), { recursive: true });
  // deploy-local puts Homebrew first; here the stubs below must win.
  const deploy = path.join(repo, 'scripts/deploy-local');
  writeFileSync(deploy, readFileSync(deploy, 'utf8').replace(/^export PATH=.*$/m, ''));
  writeFileSync(path.join(repo, 'VERSION'), '1.0.1\n');
  const bin = path.join(home, 'shims');
  mkdirSync(bin);
  const log = path.join(home, 'calls.log');
  const shim = (name, body) => {
    writeFileSync(path.join(bin, name), `#!/bin/bash\n${body}\n`);
    chmodSync(path.join(bin, name), 0o755);
  };
  shim('dotnet', `echo "publish $(cat "${repo}/VERSION")" >> "${log}"; while [ $# -gt 0 ]; do if [ "$1" = "-o" ]; then mkdir -p "$2"; touch "$2/Tutti.Node"; fi; shift; done`);
  shim('npm', 'exit 0');
  shim('uname', 'if [ "$1" = "-m" ]; then echo arm64; else echo Darwin; fi');
  shim('launchctl', `case "$1 $*" in bootstrap*node.plist*) echo start >> "${log}";; print*) echo "state = running";; esac`);
  shim('pgrep', 'exit 1');
  shim('pkill', 'exit 1');
  const data = path.join(home, 'Library/Application Support/Tutti');
  shim('curl', `printf '{"version":"%s"}' "$(cat "${data}/VERSION")"`);
  shim('git', `case "$1" in rev-parse) echo "commit-$(cat "${repo}/VERSION")";; *) exit 0;; esac`);
  const options = {
    cwd: repo,
    env: { HOME: home, PATH: `${bin}:/usr/bin:/bin`, TUTTI_INSTALL_WAIT: '1', TUTTI_UPDATE_POLL: '0.05', ...env },
  };
  return {
    data,
    node: runningNode(t, data),
    commit: (version) => writeFileSync(path.join(repo, 'VERSION'), `${version}\n`),
    run: (script, ...args) => start('/bin/bash', [path.join(repo, script), ...args], options),
    calls: () => read(log).trim().split('\n'),
    restarts: () => read(log).split('\n').filter((l) => l === 'start').length,
  };
}

// AC1, AC3: the job finishes first, and the commits made meanwhile cost one restart.
test('an upgrade waits for running jobs and installs the newest commit with one restart', posixOnly, async (t) => {
  const box = mac(t);
  const first = box.run('scripts/deploy-local', '--no-https');
  await until(() => first.output.includes('waits for 1 running job'), () => first.output || 'no output');
  assert.deepEqual([box.restarts(), first.code], [0, null]);

  box.commit('1.0.2');
  const second = box.run('scripts/deploy-local', '--no-https');
  box.commit('1.0.3');
  const third = box.run('scripts/deploy-local', '--no-https');
  await wait(200);
  box.node.jobs = 0;
  await until(() => [first, second, third].every((r) => r.code !== null), 'every deploy ends');
  assert.deepEqual([first.code, second.code, third.code], [0, 0, 0], first.output + second.output + third.output);
  assert.equal(box.restarts(), 1);
  assert.equal(read(path.join(box.data, 'VERSION')).trim(), '1.0.3');
  assert.equal(existsSync(path.join(box.node.dir, 'request')), false);
});

// AC4: the old version keeps running, and it is tried again later.
test('when the wait runs out the old version stays and the deploy tries again', posixOnly, async (t) => {
  const box = mac(t, { TUTTI_UPDATE_WAIT: '1', TUTTI_UPDATE_RETRY: '1' });
  const run = box.run('scripts/deploy-local', '--no-https');
  await until(() => run.output.includes('trying again'), 'the wait runs out');
  assert.equal(box.restarts(), 0);
  await until(() => box.node.requests.has('later'), 'the node is told about the next try');
  box.node.jobs = 0;
  await until(() => run.code !== null, 'the next try installs');
  assert.equal(run.code, 0, run.output);
  assert.equal(box.restarts(), 1);
});

test('the installer alone exits with 75 when the wait runs out', posixOnly, async (t) => {
  const box = mac(t, { TUTTI_UPDATE_WAIT: '0' });
  const run = box.run('installer/macos/install.sh', '--no-https');
  await until(() => run.code !== null, 'it gives up');
  assert.equal(run.code, 75, run.output);
  assert.equal(box.restarts(), 0);
  assert.equal(existsSync(path.join(box.data, 'bin.new')), false);
});

// AC5: --force, also while another deploy waits; Update now in the app writes the same file.
test('--force installs now and ends the wait of another deploy', posixOnly, async (t) => {
  const box = mac(t);
  const waiting = box.run('scripts/deploy-local', '--no-https');
  await until(() => waiting.output.includes('waits for 1 running job'), 'it waits');
  const forced = box.run('scripts/deploy-local', '--force', '--no-https');
  await until(() => waiting.code !== null && forced.code !== null, 'both end');
  assert.deepEqual([waiting.code, forced.code], [0, 0], waiting.output + forced.output);
  assert.equal(box.restarts(), 1);
});

test('a node that does not answer, or none at all, holds nothing up', posixOnly, () => {
  const data = mkdtempSync(path.join(os.tmpdir(), 'tutti-drain-'));
  const drain = () => spawnSync('/bin/bash', ['-c', 'source "$0"; tutti_drain "$1" 1.0.1; code=$?; tutti_drain_end "$1"; exit $code',
    path.join(repoRoot, 'installer/drain.sh'), data], { encoding: 'utf8', timeout: 15_000, env: { ...process.env, TUTTI_UPDATE_ANSWER: '1', TUTTI_UPDATE_POLL: '0.1' } });
  assert.deepEqual([drain().status, drain().stderr], [0, '']);
  mkdirSync(path.join(data, 'update'));
  writeFileSync(path.join(data, 'update/node'), '99999999\n');
  assert.deepEqual([drain().status, drain().stderr], [0, '']);
  writeFileSync(path.join(data, 'update/node'), `${process.pid}\n`);
  const silent = drain();
  assert.equal(silent.status, 0);
  assert.match(silent.stderr, /did not answer/);
});

// AC6: Linux.
test('the Linux installer waits before it restarts the unit', posixOnly, async (t) => {
  const root = mkdtempSync(path.join(os.tmpdir(), 'tutti-drain-'));
  const [bin, app, log] = ['bin', 'app', 'calls.log'].map((p) => path.join(root, p));
  mkdirSync(bin);
  mkdirSync(app);
  writeFileSync(path.join(app, 'Tutti.Node'), '#!/bin/sh\n', { mode: 0o755 });
  writeFileSync(path.join(bin, 'systemctl'), `#!/bin/sh\necho "$*" >> "${log}"\n[ "$2" = is-active ] && echo active\nexit 0\n`, { mode: 0o755 });
  const node = runningNode(t, path.join(root, 'data/tutti'));
  const run = start('/bin/bash', [path.join(repoRoot, 'installer/linux/install.sh'), '--app', app, '--no-https'], {
    env: { HOME: root, PATH: `${bin}:/usr/bin:/bin`, XDG_CONFIG_HOME: path.join(root, 'config'), XDG_DATA_HOME: path.join(root, 'data'), TUTTI_UPDATE_POLL: '0.05' },
  });
  await until(() => run.output.includes('waits for 1 running job'), 'it waits');
  assert.equal(read(log), '');
  node.jobs = 0;
  await until(() => run.code !== null, 'it installs');
  assert.equal(run.code, 0, run.output);
  assert.match(read(log), /restart tutti-node\.service/);
});

// AC4, AC5, AC6: Windows. The wait itself runs on any system with PowerShell 7.
test('the Windows installer waits for jobs, gives up at the limit and obeys -Force', { skip: !pwsh && 'PowerShell 7 (pwsh) is not installed' }, async (t) => {
  const data = mkdtempSync(path.join(os.tmpdir(), 'tutti-drain-'));
  const node = runningNode(t, data);
  const run = (args, env = {}) => start('pwsh', ['-NoProfile', '-NonInteractive', '-Command',
    `. '${path.join(repoRoot, 'installer/windows/lib.ps1')}'; "ready=$(Wait-TuttiJobs -Version 1.0.1 ${args})"; Stop-TuttiWait`],
    { env: { ...process.env, TUTTI_DATA_DIR: data, ...env } });
  const waiting = run('');
  await until(() => waiting.output.includes('waits for 1 running job'), 'it waits');
  node.jobs = 0;
  await until(() => waiting.code !== null, 'the job finishes');
  assert.match(waiting.output, /ready=True/);
  assert.equal(existsSync(path.join(node.dir, 'request')), false);
  node.jobs = 1;
  const limited = run('', { TUTTI_UPDATE_WAIT: '0' });
  const parsed = run('-Force');
  await until(() => limited.code !== null && parsed.code !== null, 'both end');
  assert.match(parsed.output, /ready=True/);
  assert.match(limited.output, /ready=False/);
  const script = spawnSync('pwsh', ['-NoProfile', '-NonInteractive', '-Command',
    `$e = $null; [void][System.Management.Automation.Language.Parser]::ParseFile('${path.join(repoRoot, 'installer/windows/install.ps1')}', [ref]$null, [ref]$e); $e.Count`], { encoding: 'utf8' });
  assert.equal(script.stdout.trim(), '0');
});
