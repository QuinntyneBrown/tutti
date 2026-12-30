// Traces to: L2-031 AC1 (LaunchAgent in the user's Aqua session), L2-041 AC1 (restart within 10 s), L2-042 (menu-bar entry)
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync, spawnSync } from 'node:child_process';
import { chmodSync, existsSync, mkdtempSync, readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const lib = path.join(repoRoot, 'installer/macos/launchd.sh');
const render = (fn, ...args) => execFileSync('bash', ['-c', `source "$0"; ${fn} "$@"`, lib, ...args], { encoding: 'utf8' });
// The installer tests run /bin/bash with stubbed macOS tools; Windows has no /bin/bash.
const posixOnly = { skip: process.platform === 'win32' && 'needs /bin/bash' };
const key = (plist, name) => new RegExp(`<key>${name}</key>\\s*(<(?:true|false)/>|<(\\w+)>[^<]*</\\2>)`).exec(plist)?.[1];

// L2-031 AC1, L2-041 AC1
test('render_node_plist runs the node in the Aqua session, kept alive and restarted within 10 s', () => {
  const plist = render('render_node_plist', '/Users/me/Library/Application Support/Tutti/bin', '/Users/me/Library/Logs/Tutti', '/opt/homebrew/bin:/usr/bin:/bin');
  assert.match(plist, /<key>Label<\/key>\s*<string>to\.tutti\.node<\/string>/);
  assert.equal(key(plist, 'LimitLoadToSessionType'), '<string>Aqua</string>');
  assert.equal(key(plist, 'KeepAlive'), '<true/>');
  assert.equal(key(plist, 'RunAtLoad'), '<true/>');
  assert.equal(key(plist, 'ThrottleInterval'), '<integer>5</integer>');
  assert.equal(key(plist, 'ExitTimeOut'), '<integer>60</integer>'); // the 30 s stop grace fits before SIGKILL
  const args = /<key>ProgramArguments<\/key>\s*<array>([\s\S]*?)<\/array>/.exec(plist)[1];
  assert.deepEqual([...args.matchAll(/<string>([^<]+)<\/string>/g)].map((m) => m[1]), ['/Users/me/Library/Application Support/Tutti/bin/Tutti.Node']);
  assert.equal(key(plist, 'WorkingDirectory'), '<string>/Users/me/Library/Application Support/Tutti/bin</string>');
  assert.match(plist, /<key>PATH<\/key>\s*<string>\/opt\/homebrew\/bin:\/usr\/bin:\/bin<\/string>/);
  assert.match(plist, /<key>ASPNETCORE_ENVIRONMENT<\/key>\s*<string>Production<\/string>/);
  assert.equal(key(plist, 'StandardOutPath'), '<string>/Users/me/Library/Logs/Tutti/node.log</string>');
  assert.doesNotMatch(plist, /UserName|GroupName/); // a LaunchAgent runs as the signed-in user
});

// L2-042: the menu-bar entry starts with the session, and is not restarted after the user quits it.
test('render_menu_plist starts the menu-bar entry at login in the Aqua session', () => {
  const plist = render('render_menu_plist', '/Users/me/Library/Application Support/Tutti/bin', 7700);
  assert.match(plist, /<string>to\.tutti\.menu<\/string>/);
  assert.equal(key(plist, 'LimitLoadToSessionType'), '<string>Aqua</string>');
  assert.equal(key(plist, 'RunAtLoad'), '<true/>');
  assert.equal(key(plist, 'KeepAlive'), undefined);
  const args = /<key>ProgramArguments<\/key>\s*<array>([\s\S]*?)<\/array>/.exec(plist)[1];
  assert.deepEqual([...args.matchAll(/<string>([^<]+)<\/string>/g)].map((m) => m[1]), [
    '/Users/me/Library/Application Support/Tutti/bin/tutti-menu', 'http://localhost:7700/',
  ]);
});

test('plist values are XML-escaped', () => {
  assert.match(render('render_node_plist', '/a&b<c>', '/l', '/bin'), /\/a&amp;b&lt;c&gt;\/Tutti\.Node/);
  const withIssues = render('render_node_plist', '/bin', '/l', '/p', '/repo/docs/issues');
  assert.match(withIssues, /<key>Tutti__Issues__Directory<\/key>\s*<string>\/repo\/docs\/issues<\/string>/);
});

/** A HOME and PATH where dotnet, npm, swiftc and launchctl are shims that log their arguments. */
function sandbox({ running = true } = {}) {
  const dir = mkdtempSync(path.join(os.tmpdir(), 'tutti-macos-'));
  const home = path.join(dir, 'home');
  const bin = path.join(dir, 'shims');
  const log = path.join(dir, 'calls.log');
  mkdirSync(home, { recursive: true });
  mkdirSync(bin);
  const shim = (name, body = '') => {
    writeFileSync(path.join(bin, name), `#!/bin/bash\necho "${name} $*" >> "${log}"\n${body}\n`);
    chmodSync(path.join(bin, name), 0o755);
  };
  // dotnet publish -o <dir>: leave a node binary there.
  shim('dotnet', 'while [ $# -gt 0 ]; do if [ "$1" = "-o" ]; then mkdir -p "$2"; touch "$2/Tutti.Node"; fi; shift; done');
  shim('npm');
  shim('swiftc', 'while [ $# -gt 0 ]; do if [ "$1" = "-o" ]; then touch "$2"; fi; shift; done');
  shim('uname', 'if [ "$1" = "-m" ]; then echo arm64; else echo Darwin; fi');
  shim('launchctl', running ? 'if [ "$1" = "print" ]; then echo "state = running"; fi' : 'if [ "$1" = "print" ]; then echo "state = not running"; fi');
  shim('curl', 'exit 0');
  const run = (script, ...args) =>
    spawnSync('/bin/bash', [path.join(repoRoot, 'installer/macos', script), ...args], {
      encoding: 'utf8',
      env: { HOME: home, PATH: `${bin}:/usr/bin:/bin`, TUTTI_INSTALL_WAIT: '1' },
    });
  const calls = () => (existsSync(log) ? readFileSync(log, 'utf8').trim().split('\n') : []);
  return { home, run, calls, uid: execFileSync('id', ['-u'], { encoding: 'utf8' }).trim() };
}

// L2-031 AC1: the installer publishes, writes both LaunchAgents and starts them in gui/<uid>.
test('install.sh publishes the node, writes the LaunchAgents and bootstraps them in the user session', posixOnly, () => {
  const box = sandbox();
  const res = box.run('install.sh');
  assert.equal(res.status, 0, res.stderr);
  const agents = path.join(box.home, 'Library/LaunchAgents');
  const node = readFileSync(path.join(agents, 'to.tutti.node.plist'), 'utf8');
  assert.equal(key(node, 'LimitLoadToSessionType'), '<string>Aqua</string>');
  assert.equal(key(node, 'KeepAlive'), '<true/>');
  assert.ok(existsSync(path.join(agents, 'to.tutti.menu.plist')));
  const calls = box.calls();
  assert.ok(calls.some((c) => c.startsWith('npm run build')), 'builds the UI');
  assert.ok(calls.some((c) => /^dotnet publish .*-r osx-arm64 .*--self-contained/.test(c)), 'self-contained publish');
  assert.ok(calls.some((c) => c.startsWith('swiftc ')), 'builds the menu-bar entry');
  assert.ok(calls.includes(`launchctl bootstrap gui/${box.uid} ${path.join(agents, 'to.tutti.node.plist')}`));
  assert.ok(calls.includes(`launchctl bootstrap gui/${box.uid} ${path.join(agents, 'to.tutti.menu.plist')}`));
  assert.ok(calls.includes(`launchctl print gui/${box.uid}/to.tutti.node`));
  assert.match(res.stdout, /Tutti is running at http:\/\/localhost:7700\//);
});

test('install.sh fails clearly when the service does not start', posixOnly, () => {
  const box = sandbox({ running: false });
  const res = box.run('install.sh', '--skip-build');
  assert.notEqual(res.status, 0);
  assert.match(res.stderr, /did not start.*Library\/Logs\/Tutti\/node\.log/s);
});

test('uninstall.sh stops both agents and removes their plists, keeping the data', posixOnly, () => {
  const box = sandbox();
  assert.equal(box.run('install.sh', '--skip-build').status, 0);
  const data = path.join(box.home, 'Library/Application Support/Tutti');
  writeFileSync(path.join(data, 'tutti.db'), '');
  const res = box.run('uninstall.sh');
  assert.equal(res.status, 0, res.stderr);
  assert.ok(box.calls().includes(`launchctl bootout gui/${box.uid}/to.tutti.node`));
  assert.ok(box.calls().includes(`launchctl bootout gui/${box.uid}/to.tutti.menu`));
  assert.ok(!existsSync(path.join(box.home, 'Library/LaunchAgents/to.tutti.node.plist')));
  assert.ok(!existsSync(path.join(data, 'bin')), 'the program is removed');
  assert.ok(existsSync(path.join(data, 'tutti.db')), 'the data stays');
});

// The menu-bar entry compiles with the system Swift toolchain (skipped where there is none).
test('the menu-bar entry compiles', { skip: process.platform !== 'darwin' || spawnSync('which', ['swiftc']).status !== 0 }, () => {
  const out = path.join(mkdtempSync(path.join(os.tmpdir(), 'tutti-menu-')), 'tutti-menu');
  const res = spawnSync('swiftc', ['-O', path.join(repoRoot, 'installer/macos/TuttiMenu.swift'), '-o', out], { encoding: 'utf8' });
  assert.equal(res.status, 0, res.stderr);
});
