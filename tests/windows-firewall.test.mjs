// Traces to: L2-031 AC4 (Windows: the installer opens the mesh ports in Windows Firewall)
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdtempSync, mkdirSync, writeFileSync, readFileSync, existsSync } from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const lib = path.join(repoRoot, 'installer', 'windows', 'lib.ps1');
const installer = path.join(repoRoot, 'installer', 'windows', 'install.ps1');
const pwsh = spawnSync('pwsh', ['-NoProfile', '-Command', 'exit 0']).status === 0 ? 'pwsh' : null;
const skip = process.platform !== 'win32' ? 'the installer uses Windows Firewall; run on Windows'
  : pwsh ? false : 'PowerShell 7 (pwsh) is not installed';

const node = 'C:\\Users\\ada\\AppData\\Local\\Programs\\Tutti\\Tutti.Node.exe';

// Stubs shadow the firewall, elevation and task cmdlets and log each call; nothing reaches the real firewall or UAC.
// TUTTI_TEST_RULE=present makes Get-NetFirewallRule find the rule; TUTTI_TEST_UAC=declined makes Start-Process throw
// as Windows does when the user says no.
const stubs = (log, root = path.dirname(log)) => `
$global:TuttiLog = '${log.replaceAll("'", "''")}'
$env:TUTTI_APP_DIR = '${path.join(root, 'app').replaceAll("'", "''")}'
$env:TUTTI_DATA_DIR = '${path.join(root, 'data').replaceAll("'", "''")}'
$env:TUTTI_HOSTS_FILE = '${path.join(root, 'hosts').replaceAll("'", "''")}'
function global:Test-TuttiCaTrusted([string]$CaCertPath) { $true }
function New-NetFirewallRule { param($DisplayName, $Description, $Direction, $Protocol, $LocalPort, $RemoteAddress, $Program, $Action, $Profile)
  Add-Content $global:TuttiLog "new $DisplayName $Direction $Protocol $($LocalPort -join ',') $RemoteAddress $Action $Profile $Program" }
function Remove-NetFirewallRule { param($DisplayName, $ErrorAction) Add-Content $global:TuttiLog "remove $DisplayName" }
function Get-NetFirewallRule { param($DisplayName, $ErrorAction) Add-Content $global:TuttiLog "find $DisplayName"; if ($env:TUTTI_TEST_RULE -eq 'present') { [pscustomobject]@{ DisplayName = $DisplayName } } }
function Start-Process { param($FilePath, $ArgumentList, $Verb, [switch]$Wait, [switch]$PassThru, $WindowStyle)
  if ($env:TUTTI_TEST_UAC -eq 'declined') { throw 'The operation was canceled by the user.' }
  $encoded = $ArgumentList[$ArgumentList.IndexOf('-EncodedCommand') + 1]
  Add-Content $global:TuttiLog "elevate $Verb"
  Set-Content "$global:TuttiLog.cmd" ([System.Text.Encoding]::Unicode.GetString([Convert]::FromBase64String($encoded)))
  [pscustomobject]@{ ExitCode = 0 } }
function Register-ScheduledTask { param($TaskName, $Xml, [switch]$Force) Add-Content $global:TuttiLog "register $TaskName" }
function Start-ScheduledTask { param($TaskName) Add-Content $global:TuttiLog "start $TaskName" }
function Stop-ScheduledTask { param($TaskName) Add-Content $global:TuttiLog "stop $TaskName" }
function Get-ScheduledTask { param($TaskName, $ErrorAction) [pscustomobject]@{ TaskName = $TaskName } }
function Unregister-ScheduledTask { param($TaskName, [switch]$Confirm) Add-Content $global:TuttiLog "unregister $TaskName" }
function Invoke-WebRequest { param($Uri, $TimeoutSec, [switch]$UseBasicParsing) [pscustomobject]@{ StatusCode = 200 } }
function global:Stop-TuttiTray { Add-Content $global:TuttiLog 'quit tray' }
function global:Get-TuttiUserPath { 'C:\\Tools' }
function global:Set-TuttiUserPath([string]$Value) { Add-Content $global:TuttiLog "user path $Value" }
`;
// Defined after lib.ps1 is dot-sourced, so it replaces the real check.
const elevated = (yes) => `function Test-TuttiElevated { $${yes} }`;

function ps(script, env = {}) {
  return spawnSync(pwsh, ['-NoProfile', '-NonInteractive', '-Command', script],
    { encoding: 'utf8', env: { ...process.env, TUTTI_HEALTH_TIMEOUT: '1', Tutti__Mesh__MulticastPort: '', Tutti__Mesh__UnicastPort: '', ...env } });
}

function sandbox() {
  const root = mkdtempSync(path.join(os.tmpdir(), 'tutti-fw-'));
  const app = path.join(root, 'app');
  mkdirSync(app);
  writeFileSync(path.join(app, 'Tutti.Tray.exe'), '');
  writeFileSync(path.join(app, 'Tutti.Node.exe'), '');
  const log = path.join(root, 'calls.log');
  const calls = () => (existsSync(log) ? readFileSync(log, 'utf8').trim().split(/\r?\n/) : []);
  return { root, app, log, calls };
}

test('the rule lets UDP on the mesh ports reach only the node, only from the local subnet, on every profile', { skip }, () => {
  const result = ps(`. '${lib}'; Get-TuttiFirewallCommand -NodePath '${node}'`);
  assert.equal(result.status, 0, result.stderr);
  const command = result.stdout;
  assert.match(command, /Remove-NetFirewallRule -DisplayName 'Tutti mesh'/);
  assert.match(command, /New-NetFirewallRule -DisplayName 'Tutti mesh'/);
  assert.match(command, /-Direction Inbound/);
  assert.match(command, /-Protocol UDP/);
  assert.match(command, /-LocalPort 47700,47701/);
  assert.match(command, /-RemoteAddress LocalSubnet/);
  assert.match(command, /-Profile Any/);
  assert.match(command, /-Action Allow/);
  assert.ok(command.includes(`-Program '${node}'`), command);
});

test('the rule follows the configured mesh ports, and quotes the node path', { skip }, () => {
  const result = ps(`. '${lib}'; Get-TuttiFirewallCommand -NodePath 'C:\\O''Brien\\Tutti.Node.exe'`,
    { Tutti__Mesh__MulticastPort: '48800', Tutti__Mesh__UnicastPort: '48801' });
  assert.equal(result.status, 0, result.stderr);
  assert.match(result.stdout, /-LocalPort 48800,48801/);
  assert.ok(result.stdout.includes(`-Program 'C:\\O''Brien\\Tutti.Node.exe'`), result.stdout);
});

test('as an administrator, the installer adds the rule directly, replacing one already there', { skip }, () => {
  const s = sandbox();
  const result = ps(`${stubs(s.log)}; . '${lib}'; ${elevated('true')}; Install-TuttiFirewallRule -NodePath '${node}'`);
  assert.equal(result.status, 0, result.stderr);
  assert.deepEqual(s.calls(), ['remove Tutti mesh', `new Tutti mesh Inbound UDP 47700,47701 LocalSubnet Allow Any ${node}`]);
  assert.match(result.stdout, /other computers/);
});

test('without elevation, the installer asks Windows for approval and runs only the rule command elevated', { skip }, () => {
  const s = sandbox();
  const result = ps(`${stubs(s.log)}; . '${lib}'; ${elevated('false')}; Install-TuttiFirewallRule -NodePath '${node}'`);
  assert.equal(result.status, 0, result.stderr);
  assert.deepEqual(s.calls(), ['elevate RunAs']);
  const command = readFileSync(`${s.log}.cmd`, 'utf8');
  assert.match(command, /New-NetFirewallRule -DisplayName 'Tutti mesh'/);
  assert.ok(command.includes(node), command);
  assert.match(result.stdout, /other computers/);
});

test('when the user declines, the installer warns with the command to run and does not fail', { skip }, () => {
  const s = sandbox();
  const result = ps(`${stubs(s.log)}; . '${lib}'; ${elevated('false')}; Install-TuttiFirewallRule -NodePath '${node}'`, { TUTTI_TEST_UAC: 'declined' });
  assert.equal(result.status, 0, result.stderr);
  const output = result.stdout + result.stderr;
  assert.match(output, /administrator/);
  assert.match(output, /New-NetFirewallRule -DisplayName 'Tutti mesh'/);
});

test('install.ps1 -App installs the task and then the rule; -Uninstall removes both', { skip }, () => {
  const s = sandbox();
  // install.ps1 dot-sources lib.ps1 itself, so the real elevation check runs: either branch adds the rule.
  const installed = ps(`${stubs(s.log)}; & '${installer}' -App '${s.app}'`);
  assert.equal(installed.status, 0, installed.stderr);
  const after = s.calls();
  assert.deepEqual(after.slice(0, 2), ['register Tutti Node', 'start Tutti Node']);
  const direct = after.some((c) => c.startsWith('new Tutti mesh') && c.endsWith(path.join(s.app, 'Tutti.Node.exe')));
  const viaUac = after.includes('elevate RunAs') && readFileSync(`${s.log}.cmd`, 'utf8').includes(path.join(s.app, 'Tutti.Node.exe'));
  assert.ok(direct || viaUac, after.join('\n'));

  const gateway = path.join(s.app, 'gateway');
  mkdirSync(gateway, { recursive: true });
  writeFileSync(path.join(gateway, 'fixture'), 'temporary gateway');
  const removed = ps(`${stubs(s.log)}; & '${installer}' -Uninstall`, { TUTTI_TEST_RULE: 'present' });
  assert.equal(removed.status, 0, removed.stderr);
  assert.ok(!existsSync(gateway), 'uninstall removes the sandbox gateway');
  const all = s.calls();
  assert.deepEqual(all.slice(after.length, after.length + 3), ['quit tray', 'stop Tutti Node', 'unregister Tutti Node']);
  assert.ok(all.at(-1) === 'remove Tutti mesh' || (all.at(-1) === 'elevate RunAs' && /Remove-NetFirewallRule/.test(readFileSync(`${s.log}.cmd`, 'utf8'))), all.join('\n'));
});

test('uninstall does not ask for approval when there is no rule', { skip }, () => {
  const s = sandbox();
  const result = ps(`${stubs(s.log)}; . '${lib}'; ${elevated('false')}; Uninstall-TuttiFirewallRule`);
  assert.equal(result.status, 0, result.stderr);
  assert.deepEqual(s.calls(), ['find Tutti mesh']);
});
