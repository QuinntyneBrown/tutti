// Traces to: L2-031, L2-041 AC1 (Windows: per-user logon task)
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync, spawnSync } from 'node:child_process';
import { mkdtempSync, mkdirSync, writeFileSync, readFileSync, existsSync } from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const lib = path.join(repoRoot, 'installer', 'windows', 'lib.ps1');
const installer = path.join(repoRoot, 'installer', 'windows', 'install.ps1');
const pwsh = spawnSync('pwsh', ['-NoProfile', '-Command', 'exit 0']).status === 0 ? 'pwsh' : null;
const skip = process.platform !== 'win32' ? 'the installer builds Windows paths and tasks; run on Windows'
  : pwsh ? false : 'PowerShell 7 (pwsh) is not installed';

// Stubs shadow the ScheduledTasks cmdlets (a function wins over a cmdlet) and log each call.
const stubs = (log, root) => `
$global:TuttiLog = '${log.replaceAll("'", "''")}'
$env:TUTTI_APP_DIR = '${path.join(root, 'app').replaceAll("'", "''")}'
$env:TUTTI_DATA_DIR = '${path.join(root, 'data').replaceAll("'", "''")}'
$env:TUTTI_HOSTS_FILE = '${path.join(root, 'hosts').replaceAll("'", "''")}'
function global:Test-TuttiCaTrusted([string]$CaCertPath) { $true }
function Register-ScheduledTask { param($TaskName, $Xml, [switch]$Force) Add-Content $global:TuttiLog "register $TaskName"; Set-Content "$global:TuttiLog.xml" $Xml }
function Start-ScheduledTask { param($TaskName) Add-Content $global:TuttiLog "start $TaskName" }
function Stop-ScheduledTask { param($TaskName) Add-Content $global:TuttiLog "stop $TaskName" }
function Get-ScheduledTask { param($TaskName, $ErrorAction) Add-Content $global:TuttiLog "get $TaskName"; [pscustomobject]@{ TaskName = $TaskName } }
function Unregister-ScheduledTask { param($TaskName, [switch]$Confirm) Add-Content $global:TuttiLog "unregister $TaskName" }
function Invoke-WebRequest { param($Uri, $TimeoutSec, [switch]$UseBasicParsing) Add-Content $global:TuttiLog "health $Uri"; if ($env:TUTTI_TEST_HEALTH -eq 'down') { throw 'refused' }; [pscustomobject]@{ StatusCode = 200 } }
function global:Stop-TuttiTray { Add-Content $global:TuttiLog 'quit tray' }
function global:Get-TuttiUserPath { 'C:\\Tools' }
function global:Set-TuttiUserPath([string]$Value) { Add-Content $global:TuttiLog "user path $Value" }
# install.ps1 also adds the mesh firewall rule (L2-031 AC4, windows-firewall.test.mjs): keep it off the real firewall and UAC.
function New-NetFirewallRule { }
function Remove-NetFirewallRule { }
function Get-NetFirewallRule { }
function Start-Process { [pscustomobject]@{ ExitCode = 0 } }
`;

function ps(script) {
  return spawnSync(pwsh, ['-NoProfile', '-NonInteractive', '-Command', script], { encoding: 'utf8', env: { ...process.env, TUTTI_HEALTH_TIMEOUT: '1' } });
}

const xml = (tray, user) =>
  execFileSync(pwsh, ['-NoProfile', '-NonInteractive', '-Command', `. '${lib}'; Get-TuttiTaskXml -TrayPath '${tray}' -UserId '${user}'`], { encoding: 'utf8' });
const element = (doc, name) => new RegExp(`<${name}>([^<]*)</${name}>`).exec(doc)?.[1];

function sandbox() {
  const root = mkdtempSync(path.join(os.tmpdir(), 'tutti-task-'));
  const app = path.join(root, 'app');
  mkdirSync(app);
  writeFileSync(path.join(app, 'Tutti.Tray.exe'), '');
  writeFileSync(path.join(app, 'Tutti.Node.exe'), '');
  const log = path.join(root, 'calls.log');
  const calls = () => (existsSync(log) ? readFileSync(log, 'utf8').trim().split(/\r?\n/) : []);
  return { root, app, log, calls };
}

// L2-031: in the user's session, as the user, without elevation; L2-041 AC1: at sign-in, and again if the tray fails.
test('the task starts the tray at the user\'s sign-in, in their session, without elevation', { skip }, () => {
  const doc = xml('C:\\Users\\ada\\AppData\\Local\\Programs\\Tutti\\Tutti.Tray.exe', 'PC\\ada');
  assert.match(doc, /<LogonTrigger>\s*<Enabled>true<\/Enabled>\s*<UserId>PC\\ada<\/UserId>\s*<\/LogonTrigger>/);
  assert.equal(element(doc, 'LogonType'), 'InteractiveToken');
  assert.equal(element(doc, 'RunLevel'), 'LeastPrivilege');
  assert.equal(element(doc, 'Command'), 'C:\\Users\\ada\\AppData\\Local\\Programs\\Tutti\\Tutti.Tray.exe');
  assert.equal(element(doc, 'WorkingDirectory'), 'C:\\Users\\ada\\AppData\\Local\\Programs\\Tutti');
  assert.match(doc, /<RestartOnFailure>\s*<Interval>PT1M<\/Interval>\s*<Count>999<\/Count>\s*<\/RestartOnFailure>/);
  assert.equal(element(doc, 'ExecutionTimeLimit'), 'PT0S', 'no time limit');
  assert.equal(element(doc, 'MultipleInstancesPolicy'), 'IgnoreNew');
  assert.equal(element(doc, 'DisallowStartIfOnBatteries'), 'false');
  assert.equal(element(doc, 'StopIfGoingOnBatteries'), 'false');
});

test('task values are XML-escaped', { skip }, () => {
  const doc = xml('C:\\A&B <x>\\Tutti.Tray.exe', 'PC\\a&b');
  assert.equal(element(doc, 'Command'), 'C:\\A&amp;B &lt;x&gt;\\Tutti.Tray.exe');
  assert.match(doc, /<UserId>PC\\a&amp;b<\/UserId>/);
});

test('install registers and starts the task, and waits for the node to answer', { skip }, () => {
  const s = sandbox();
  const result = ps(`${stubs(s.log, s.root)}; . '${lib}'; Install-TuttiTask -AppDir '${s.app}'`);
  assert.equal(result.status, 0, result.stderr);
  assert.deepEqual(s.calls(), ['register Tutti Node', 'start Tutti Node', 'health http://localhost:7700/api/health']);
  assert.match(readFileSync(`${s.log}.xml`, 'utf8'), /Tutti\.Tray\.exe<\/Command>/);
  assert.match(result.stdout, /Tutti is running at http:\/\/localhost:7700/);
});

test('install fails when the node does not answer', { skip }, () => {
  const s = sandbox();
  const result = ps(`$env:TUTTI_TEST_HEALTH = 'down'; ${stubs(s.log, s.root)}; . '${lib}'; Install-TuttiTask -AppDir '${s.app}'`);
  assert.notEqual(result.status, 0);
  assert.match(result.stderr + result.stdout, /did not answer/);
});

test('install refuses a folder without the tray and the node', { skip }, () => {
  const s = sandbox();
  const result = ps(`${stubs(s.log, s.root)}; . '${lib}'; Install-TuttiTask -AppDir '${path.join(s.root, 'empty')}'`);
  assert.notEqual(result.status, 0);
  assert.match(result.stderr + result.stdout, /No Tutti\.Tray\.exe/);
  assert.deepEqual(s.calls(), []);
});

test('install.ps1 -App installs and -Uninstall removes the task but keeps the data', { skip }, () => {
  const s = sandbox();
  const installed = ps(`${stubs(s.log, s.root)}; & '${installer}' -App '${s.app}'`);
  assert.equal(installed.status, 0, installed.stderr);
  const gateway = path.join(s.app, 'gateway');
  mkdirSync(gateway, { recursive: true });
  writeFileSync(path.join(gateway, 'fixture'), 'temporary gateway');
  const removed = ps(`${stubs(s.log, s.root)}; & '${installer}' -Uninstall`);
  assert.equal(removed.status, 0, removed.stderr);
  assert.ok(!existsSync(gateway), 'uninstall removes the sandbox gateway');
  assert.deepEqual(s.calls().slice(-4), ['quit tray', 'get Tutti Node', 'stop Tutti Node', 'unregister Tutti Node']);
  assert.match(removed.stdout, /Your data stays in/);
});
