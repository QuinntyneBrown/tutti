// Traces to: L2-079 AC9 (the installers put tutti on the user's PATH; uninstalling removes it)
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync, spawnSync } from 'node:child_process';
import { chmodSync, existsSync, lstatSync, mkdirSync, mkdtempSync, readFileSync, readlinkSync, symlinkSync, writeFileSync } from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const lib = path.join(repoRoot, 'installer/tutti-command.sh');
const posixOnly = { skip: process.platform === 'win32' && 'needs bash and symbolic links' };
const MARK = '# Added by Tutti for the tutti command';

/** A home folder and a published Tutti folder whose tutti prints a version. */
function box() {
  const root = mkdtempSync(path.join(os.tmpdir(), 'tutti-command-'));
  const home = path.join(root, 'home dir'); // a space, as in "Application Support"
  const bin = path.join(root, 'Application Support', 'Tutti', 'bin');
  mkdirSync(home, { recursive: true });
  mkdirSync(bin, { recursive: true });
  writeFileSync(path.join(bin, 'tutti'), '#!/bin/sh\necho 0.1.99\n');
  chmodSync(path.join(bin, 'tutti'), 0o755);
  const call = (fn, ...args) => execFileSync('bash', ['-c', `source "$0"; ${fn} "$@"`, lib, ...args], { encoding: 'utf8' });
  /** A new terminal: a clean login environment that reads the given profile, then runs tutti --version. */
  const newTerminal = (profile) =>
    spawnSync('/usr/bin/env', ['-i', `HOME=${home}`, 'PATH=/usr/bin:/bin', 'bash', '-c', `. "$HOME/${profile}"; tutti --version`], { encoding: 'utf8' });
  return { home, bin, call, newTerminal };
}

test('link_tutti_command links tutti into ~/.local/bin and a new terminal finds it', posixOnly, () => {
  const b = box();
  writeFileSync(path.join(b.home, '.bash_profile'), 'export EDITOR=vim\n');
  b.call('link_tutti_command', b.bin, b.home, '.zprofile', '.bash_profile');

  const link = path.join(b.home, '.local/bin/tutti');
  assert.ok(lstatSync(link).isSymbolicLink());
  assert.equal(readlinkSync(link), path.join(b.bin, 'tutti'));
  for (const profile of ['.zprofile', '.bash_profile']) {
    const res = b.newTerminal(profile);
    assert.equal(res.status, 0, res.stderr);
    assert.equal(res.stdout.trim(), '0.1.99');
  }
  assert.match(readFileSync(path.join(b.home, '.bash_profile'), 'utf8'), /^export EDITOR=vim$/m, 'keeps what was there');
});

test('linking again adds the PATH line once, and the line adds nothing when the folder is already on PATH', posixOnly, () => {
  const b = box();
  b.call('link_tutti_command', b.bin, b.home, '.zprofile');
  b.call('link_tutti_command', b.bin, b.home, '.zprofile');
  const lines = readFileSync(path.join(b.home, '.zprofile'), 'utf8').split('\n').filter((l) => l.includes(MARK));
  assert.equal(lines.length, 1);
  const res = spawnSync('/usr/bin/env', ['-i', `HOME=${b.home}`, `PATH=${b.home}/.local/bin:/usr/bin:/bin`, 'bash', '-c', '. "$HOME/.zprofile"; printf %s "$PATH"'],
    { encoding: 'utf8' });
  assert.equal(res.stdout, `${b.home}/.local/bin:/usr/bin:/bin`);
});

test('a profile that does not exist is created only when it is the first one named', posixOnly, () => {
  const b = box();
  b.call('link_tutti_command', b.bin, b.home, '.zprofile', '.bash_profile');
  assert.ok(existsSync(path.join(b.home, '.zprofile')));
  assert.ok(!existsSync(path.join(b.home, '.bash_profile')));
});

test('unlink_tutti_command removes the link and the PATH line, and leaves another tutti alone', posixOnly, () => {
  const b = box();
  writeFileSync(path.join(b.home, '.zprofile'), 'export EDITOR=vim\n');
  b.call('link_tutti_command', b.bin, b.home, '.zprofile');
  b.call('unlink_tutti_command', b.bin, b.home, '.zprofile');
  assert.ok(!existsSync(path.join(b.home, '.local/bin/tutti')));
  assert.equal(readFileSync(path.join(b.home, '.zprofile'), 'utf8'), 'export EDITOR=vim\n');

  // A tutti of someone else's stays.
  writeFileSync(path.join(b.home, '.local/bin/tutti'), '#!/bin/sh\n');
  b.call('unlink_tutti_command', b.bin, b.home, '.zprofile');
  assert.ok(existsSync(path.join(b.home, '.local/bin/tutti')));
});

/** The macOS installer with dotnet, npm, swiftc and launchctl as shims (as service-macos.test.mjs does). */
function macSandbox() {
  const dir = mkdtempSync(path.join(os.tmpdir(), 'tutti-macos-cli-'));
  const home = path.join(dir, 'home');
  const shims = path.join(dir, 'shims');
  const log = path.join(dir, 'calls.log');
  mkdirSync(home, { recursive: true });
  mkdirSync(shims);
  const shim = (name, body = '') => {
    writeFileSync(path.join(shims, name), `#!/bin/bash\necho "${name} $*" >> "${log}"\n${body}\n`);
    chmodSync(path.join(shims, name), 0o755);
  };
  shim('dotnet', 'if [ "$1 $2" = "tool update" ]; then mkdir -p "$HOME/.dotnet/tools"; touch "$HOME/.dotnet/tools/tutti"; chmod +x "$HOME/.dotnet/tools/tutti"; fi; while [ $# -gt 0 ]; do if [ "$1" = "-o" ]; then mkdir -p "$2"; touch "$2/Tutti.Node"; printf "#!/bin/sh\\necho 0.1.99\\n" > "$2/tutti"; chmod +x "$2/tutti"; fi; shift; done');
  shim('npm');
  shim('swiftc', 'while [ $# -gt 0 ]; do if [ "$1" = "-o" ]; then touch "$2"; fi; shift; done');
  shim('uname', 'if [ "$1" = "-m" ]; then echo arm64; else echo Darwin; fi');
  shim('launchctl', 'if [ "$1" = "print" ]; then echo "state = running"; fi');
  const run = (script, ...args) =>
    spawnSync('/bin/bash', [path.join(repoRoot, 'installer/macos', script), ...args], {
      encoding: 'utf8',
      env: { HOME: home, PATH: `${shims}:/usr/bin:/bin`, TUTTI_INSTALL_WAIT: '1' },
    });
  const calls = () => (existsSync(log) ? readFileSync(log, 'utf8').trim().split('\n') : []);
  return { home, run, calls };
}

test('the macOS installer keeps its worker copy and puts the .NET global tool on PATH; uninstalling removes it', { skip: process.platform === 'win32' && 'macOS installer' }, () => {
  const box = macSandbox();
  const res = box.run('install.sh', '--no-https');
  assert.equal(res.status, 0, res.stderr);
  assert.ok(box.calls().some((c) => /^dotnet publish .*backend\/src\/Tutti\.Cli\/Tutti\.Cli\.csproj .*-r osx-arm64 .*--self-contained/.test(c)));
  const link = path.join(box.home, '.local/bin/tutti');
  assert.ok(box.calls().some(c => c.startsWith('dotnet tool update --global QuinntyneBrown.Tutti.Cli --version ')));
  assert.equal(readlinkSync(link), path.join(box.home, '.dotnet/tools/tutti'));
  assert.match(readFileSync(path.join(box.home, '.zprofile'), 'utf8'), new RegExp(MARK));
  assert.match(res.stdout, /tutti --version/);

  const gone = box.run('uninstall.sh');
  assert.equal(gone.status, 0, gone.stderr);
  assert.ok(box.calls().includes('dotnet tool uninstall --global QuinntyneBrown.Tutti.Cli'));
  assert.ok(!existsSync(link));
  assert.doesNotMatch(readFileSync(path.join(box.home, '.zprofile'), 'utf8'), new RegExp(MARK));
});

test('the Linux installer links tutti from the published folder; --uninstall removes it', posixOnly, () => {
  const root = mkdtempSync(path.join(os.tmpdir(), 'tutti-linux-cli-'));
  const app = path.join(root, 'app');
  const shims = path.join(root, 'shims');
  mkdirSync(app);
  mkdirSync(shims);
  writeFileSync(path.join(app, 'Tutti.Node'), '#!/bin/sh\nexit 0\n', { mode: 0o755 });
  writeFileSync(path.join(app, 'tutti'), '#!/bin/sh\necho 0.1.99\n', { mode: 0o755 });
  writeFileSync(path.join(shims, 'systemctl'), '#!/bin/sh\n[ "$2" = "is-active" ] && echo active\nexit 0\n', { mode: 0o755 });
  const env = { ...process.env, HOME: root, XDG_CONFIG_HOME: path.join(root, 'config'), XDG_DATA_HOME: path.join(root, 'data'), TUTTI_ACTIVE_TIMEOUT: '1', TUTTI_ALLOW_SUDO: '0', TUTTI_HOSTS_FILE: path.join(root, 'hosts'), TUTTI_SYSTEMD_DIR: path.join(root, 'systemd'), TUTTI_CA_TRUST_DIR: path.join(root, 'ca'), PATH: `${shims}:${process.env.PATH}` };
  const installer = path.join(repoRoot, 'installer/linux/install.sh');

  const res = spawnSync('bash', [installer, '--app', app], { env, encoding: 'utf8' });
  assert.equal(res.status, 0, res.stderr);
  assert.equal(readlinkSync(path.join(root, '.local/bin/tutti')), path.join(app, 'tutti'));
  assert.match(readFileSync(path.join(root, '.profile'), 'utf8'), new RegExp(MARK));

  const gone = spawnSync('bash', [installer, '--uninstall'], { env, encoding: 'utf8' });
  assert.equal(gone.status, 0, gone.stderr);
  assert.ok(!existsSync(path.join(root, '.local/bin/tutti')));
  assert.doesNotMatch(readFileSync(path.join(root, '.profile'), 'utf8'), new RegExp(MARK));

  // Another program's tutti link is not Tutti's to remove.
  const other = path.join(root, 'other');
  mkdirSync(other);
  writeFileSync(path.join(other, 'tutti'), '#!/bin/sh\n', { mode: 0o755 });
  symlinkSync(path.join(other, 'tutti'), path.join(root, '.local/bin/tutti'));
  assert.equal(spawnSync('bash', [installer, '--uninstall'], { env, encoding: 'utf8' }).status, 0);
  assert.equal(readlinkSync(path.join(root, '.local/bin/tutti')), path.join(other, 'tutti'));
});

// Windows: the installer adds its folder, which holds tutti.exe, to the user's PATH, once; uninstalling takes it out.
const pwsh = spawnSync('pwsh', ['-NoProfile', '-Command', 'exit 0']).status === 0 ? 'pwsh' : null;
test('the Windows installer adds its folder to the user PATH once and removes it on uninstall',
  { skip: process.platform !== 'win32' ? 'the user PATH is a Windows setting; run on Windows' : pwsh ? false : 'PowerShell 7 (pwsh) is not installed' }, () => {
    const lib = path.join(repoRoot, 'installer', 'windows', 'lib.ps1');
    const script = `
      $global:UserPath = 'C:\\Tools;C:\\Users\\ada\\bin'
      function global:Get-TuttiUserPath { $global:UserPath }
      function global:Set-TuttiUserPath([string]$Value) { $global:UserPath = $Value }
      . '${lib.replaceAll("'", "''")}'
      Add-TuttiCommandPath -AppDir 'C:\\Users\\ada\\AppData\\Local\\Programs\\Tutti'
      Add-TuttiCommandPath -AppDir 'C:\\Users\\ada\\AppData\\Local\\Programs\\Tutti'
      Write-Output "after-add=$global:UserPath"
      Remove-TuttiCommandPath -AppDir 'C:\\Users\\ada\\AppData\\Local\\Programs\\Tutti'
      Write-Output "after-remove=$global:UserPath"`;
    const res = spawnSync(pwsh, ['-NoProfile', '-Command', script], { encoding: 'utf8' });
    assert.equal(res.status, 0, res.stderr);
    assert.match(res.stdout, /after-add=C:\\Tools;C:\\Users\\ada\\bin;C:\\Users\\ada\\AppData\\Local\\Programs\\Tutti$/m);
    assert.match(res.stdout, /after-remove=C:\\Tools;C:\\Users\\ada\\bin$/m);
  });
