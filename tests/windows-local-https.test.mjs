// Traces to: L2-058 AC1, AC2, AC6, AC7, AC8 (Windows local HTTPS at https://tutti.local)
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync, spawnSync } from 'node:child_process';
import { createPrivateKey, X509Certificate } from 'node:crypto';
import { existsSync, mkdirSync, mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import http from 'node:http';
import https from 'node:https';
import net from 'node:net';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { startGateway } from '../scripts/lib/gateway.mjs';
import { listen } from './helpers.mjs';

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const lib = path.join(repoRoot, 'installer', 'windows', 'lib.ps1');
const installer = path.join(repoRoot, 'installer', 'windows', 'install.ps1');
const pwsh = spawnSync('pwsh', ['-NoProfile', '-Command', 'exit 0']).status === 0 ? 'pwsh' : null;
const skip = pwsh ? false : 'PowerShell 7 (pwsh) is not installed';
const psLit = (s) => `'${String(s).replaceAll("'", "''")}'`;

function runPs(script, env = {}) {
  return spawnSync(pwsh, ['-NoProfile', '-NonInteractive', '-Command', script], {
    encoding: 'utf8',
    env: { ...process.env, TUTTI_HEALTH_TIMEOUT: '1', ...env },
  });
}

function waitListening(server) {
  return server.listening ? Promise.resolve() : new Promise((resolve) => server.once('listening', resolve));
}

function reservePort() {
  return new Promise((resolve, reject) => {
    const s = net.createServer();
    s.listen(0, '127.0.0.1', () => {
      const { port } = s.address();
      s.close((err) => (err ? reject(err) : resolve(port)));
    });
    s.on('error', reject);
  });
}

function httpsGet({ port, path: reqPath, headers, ca, servername }) {
  return new Promise((resolve, reject) => {
    const req = https.request({ host: '127.0.0.1', port, path: reqPath, headers, ca, servername }, (res) => {
      let body = '';
      res.setEncoding('utf8');
      res.on('data', (chunk) => { body += chunk; });
      res.on('end', () => resolve({ status: res.statusCode, headers: res.headers, body }));
    });
    req.on('error', reject);
    req.end();
  });
}

function httpGet({ port, path: reqPath, headers }) {
  return new Promise((resolve, reject) => {
    const req = http.request({ host: '127.0.0.1', port, path: reqPath, headers }, (res) => {
      let body = '';
      res.setEncoding('utf8');
      res.on('data', (chunk) => { body += chunk; });
      res.on('end', () => resolve({ status: res.statusCode, headers: res.headers, body }));
    });
    req.on('error', reject);
    req.end();
  });
}

// L2-058 AC6, AC8: pure .NET CA + server cert generation in PowerShell, renewal, and live TLS verification with gateway.mjs.
test('Ensure-TuttiLocalCert creates a local CA and server cert, reuses the CA, renews expiring certs, and works with gateway.mjs', { skip }, async () => {
  const root = mkdtempSync(path.join(os.tmpdir(), 'tutti-win-tls-'));
  const tlsDir = path.join(root, 'tls');

  const first = runPs(`. ${psLit(lib)}; Ensure-TuttiLocalCert -TlsDir ${psLit(tlsDir)} -HostName 'tutti.local'`);
  assert.equal(first.status, 0, first.stderr + first.stdout);

  const caPem = readFileSync(path.join(tlsDir, 'ca.pem'));
  const caKey = readFileSync(path.join(tlsDir, 'ca-key.pem'), 'utf8');
  const certPem = readFileSync(path.join(tlsDir, 'tutti.local.pem'));
  const keyPem = readFileSync(path.join(tlsDir, 'tutti.local-key.pem'), 'utf8');

  assert.match(caKey, /BEGIN (?:RSA )?PRIVATE KEY/);
  assert.match(keyPem, /BEGIN (?:RSA )?PRIVATE KEY/);

  const ca = new X509Certificate(caPem);
  const leaf = new X509Certificate(certPem);
  assert.equal(ca.ca, true, 'CA has basicConstraints CA:TRUE');
  assert.match(ca.subject, /CN=Tutti Local CA/);
  assert.equal(leaf.ca, false, 'server cert is not a CA');
  assert.equal(leaf.subjectAltName, 'DNS:tutti.local');
  assert.equal(leaf.checkIssued(ca), true, 'server cert is issued by local CA');
  assert.equal(leaf.verify(ca.publicKey), true, 'server cert signature verifies against CA');
  assert.equal(leaf.publicKey.asymmetricKeyType, 'rsa');
  assert.equal(leaf.publicKey.asymmetricKeyDetails.modulusLength, 2048);
  const days = (Date.parse(leaf.validTo) - Date.parse(leaf.validFrom)) / (24 * 60 * 60 * 1000);
  assert.ok(days > 800 && days <= 826, `validity ${days} days must be <= 825 days`);

  // Second run reuses both CA and server certificate unchanged.
  const second = runPs(`. ${psLit(lib)}; Ensure-TuttiLocalCert -TlsDir ${psLit(tlsDir)} -HostName 'tutti.local'`);
  assert.equal(second.status, 0, second.stderr + second.stdout);
  assert.equal(new X509Certificate(readFileSync(path.join(tlsDir, 'ca.pem'))).fingerprint256, ca.fingerprint256);
  assert.equal(new X509Certificate(readFileSync(path.join(tlsDir, 'tutti.local.pem'))).serialNumber, leaf.serialNumber);

  // Renews a server cert expiring within 30 days while keeping the same CA.
  const shortLived = runPs(`. ${psLit(lib)}; Ensure-TuttiLocalCert -TlsDir ${psLit(tlsDir)} -HostName 'tutti.local' -LeafDays 10 -ForceLeaf`);
  assert.equal(shortLived.status, 0, shortLived.stderr + shortLived.stdout);
  const shortLeaf = new X509Certificate(readFileSync(path.join(tlsDir, 'tutti.local.pem')));
  const renewed = runPs(`. ${psLit(lib)}; Ensure-TuttiLocalCert -TlsDir ${psLit(tlsDir)} -HostName 'tutti.local'`);
  assert.equal(renewed.status, 0, renewed.stderr + renewed.stdout);
  const renewedLeaf = new X509Certificate(readFileSync(path.join(tlsDir, 'tutti.local.pem')));
  assert.equal(new X509Certificate(readFileSync(path.join(tlsDir, 'ca.pem'))).fingerprint256, ca.fingerprint256, 'same CA kept');
  assert.notEqual(renewedLeaf.serialNumber, shortLeaf.serialNumber, 'expiring cert was renewed');
  assert.ok((Date.parse(renewedLeaf.validTo) - Date.now()) / (24 * 60 * 60 * 1000) > 800);

  // End-to-end TLS check: real gateway.mjs serving the PowerShell-generated cert + key.
  const node = await listen((req, res) => {
    res.writeHead(200, { 'Content-Type': 'application/json' });
    res.end(JSON.stringify({ status: 'healthy', host: req.headers.host }));
  });
  const httpsPort = await reservePort();
  const running = startGateway({
    apiUrl: `http://127.0.0.1:${node.port}`,
    publicHostname: 'tutti.local',
    upstreamHost: `127.0.0.1:${node.port}`,
    bindAddress: '127.0.0.1',
    httpsPort,
    httpPort: 0,
    tlsCert: path.join(tlsDir, 'tutti.local.pem'),
    tlsKey: path.join(tlsDir, 'tutti.local-key.pem'),
  });
  try {
    await Promise.all([waitListening(running.httpsServer), waitListening(running.httpServer)]);
    const httpPort = running.httpServer.address().port;

    const ok = await httpsGet({
      port: httpsPort,
      path: '/api/health',
      headers: { host: 'tutti.local' },
      ca: caPem,
      servername: 'tutti.local',
    });
    assert.equal(ok.status, 200);
    assert.deepEqual(JSON.parse(ok.body), { status: 'healthy', host: `127.0.0.1:${node.port}` });
    assert.match(ok.headers['strict-transport-security'], /max-age/);

    const badHost = await httpsGet({
      port: httpsPort,
      path: '/api/health',
      headers: { host: 'other.local' },
      ca: caPem,
      servername: 'tutti.local',
    });
    assert.equal(badHost.status, 421);

    const redirect = await httpGet({ port: httpPort, path: '/jobs', headers: { host: 'tutti.local' } });
    assert.equal(redirect.status, 308);
    assert.equal(redirect.headers.location, `https://tutti.local:${httpsPort}/jobs`);
  } finally {
    running.stop();
    await node.close();
  }

  // Replacing a missing CA re-issues both CA and matching server certificate.
  const replaced = runPs(`
    . ${psLit(lib)}
    Remove-Item -LiteralPath ${psLit(path.join(tlsDir, 'ca.pem'))} -Force
    Ensure-TuttiLocalCert -TlsDir ${psLit(tlsDir)} -HostName 'tutti.local'
  `);
  assert.equal(replaced.status, 0, replaced.stderr + replaced.stdout);
  const newCa = new X509Certificate(readFileSync(path.join(tlsDir, 'ca.pem')));
  const newLeaf = new X509Certificate(readFileSync(path.join(tlsDir, 'tutti.local.pem')));
  assert.notEqual(newCa.fingerprint256, ca.fingerprint256);
  assert.equal(newLeaf.verify(newCa.publicKey), true, 're-issued server cert verifies against replacement CA');

  // Verify the PowerShell 5.1 PKCS#1 RSA DER fallback encodes a valid 2048-bit RSA private key readable by Node.js.
  const pkcs1 = runPs(`. ${psLit(lib)}; $k = New-TuttiRsa2048; try { ConvertTo-TuttiRsaPkcs1Pem -Rsa $k } finally { $k.Dispose() }`);
  assert.equal(pkcs1.status, 0, pkcs1.stderr);
  const parsedKey = createPrivateKey(pkcs1.stdout);
  assert.equal(parsedKey.asymmetricKeyType, 'rsa');
  assert.equal(parsedKey.asymmetricKeyDetails.modulusLength, 2048);
});

// L2-058 AC7: marked hosts file updates are idempotent and uninstall removes only Tutti's lines.
test('Update-TuttiHostsLines and Remove-TuttiHostsLines manage only Tutti-marked entries', { skip }, () => {
  const script = `
    . ${psLit(lib)}
    $initial = @('# Existing comment', '127.0.0.1 localhost', '10.0.0.5 printer.local')
    $once = Update-TuttiHostsLines -Lines $initial -HostName 'tutti.local'
    $twice = Update-TuttiHostsLines -Lines $once -HostName 'tutti.local'
    $changed = Update-TuttiHostsLines -Lines $twice -HostName 'tutti-dev.local'
    $removed = Remove-TuttiHostsLines -Lines $changed
    $manual = Update-TuttiHostsLines -Lines @('127.0.0.1 tutti.local') -HostName 'tutti.local'
    [pscustomobject]@{
      once = $once
      twice = $twice
      changed = $changed
      removed = $removed
      manual = $manual
    } | ConvertTo-Json -Depth 4
  `;
  const res = runPs(script);
  assert.equal(res.status, 0, res.stderr);
  const out = JSON.parse(res.stdout);
  assert.deepEqual(out.once, ['# Existing comment', '127.0.0.1 localhost', '10.0.0.5 printer.local', '127.0.0.1 tutti.local # Added by Tutti']);
  assert.deepEqual(out.twice, out.once);
  assert.deepEqual(out.changed, ['# Existing comment', '127.0.0.1 localhost', '10.0.0.5 printer.local', '127.0.0.1 tutti-dev.local # Added by Tutti']);
  assert.deepEqual(out.removed, ['# Existing comment', '127.0.0.1 localhost', '10.0.0.5 printer.local']);
  assert.deepEqual(out.manual, ['127.0.0.1 tutti.local']);
});

// L2-058 AC6: staging gateway scripts and writing gateway.json.
test('Install-TuttiGatewayFiles and Write-TuttiGatewayConfig stage scripts and write loopback config', { skip }, () => {
  const root = mkdtempSync(path.join(os.tmpdir(), 'tutti-win-gw-'));
  const appDir = path.join(root, 'app');
  const tlsDir = path.join(root, 'data', 'tls');
  mkdirSync(appDir, { recursive: true });
  mkdirSync(tlsDir, { recursive: true });

  const script = `
    . ${psLit(lib)}
    Install-TuttiGatewayFiles -RepoRoot ${psLit(repoRoot)} -AppDir ${psLit(appDir)}
    Write-TuttiGatewayConfig -AppDir ${psLit(appDir)} -TlsDir ${psLit(tlsDir)} -DataDir ${psLit(path.join(root, 'data'))} -HostName 'tutti.local' -Port 7700 -NodePath 'C:\\Program Files\\nodejs\\node.exe'
  `;
  const res = runPs(script);
  assert.equal(res.status, 0, res.stderr);
  for (const file of ['gateway.mjs', 'issues-viewer-handler.mjs', 'network-cert.mjs', 'home-network.mjs']) {
    assert.ok(existsSync(path.join(appDir, 'gateway', file)), `missing ${file}`);
  }
  const cfg = JSON.parse(readFileSync(path.join(appDir, 'gateway', 'gateway.json'), 'utf8'));
  assert.equal(cfg.nodePath, 'C:\\Program Files\\nodejs\\node.exe');
  assert.equal(cfg.scriptPath, path.join(appDir, 'gateway', 'gateway.mjs'));
  assert.equal(cfg.publicHostname, 'tutti.local');
  assert.equal(cfg.upstreamHost, '127.0.0.1:7700');
  assert.equal(cfg.apiUrl, 'http://127.0.0.1:7700');
  assert.equal(cfg.bindAddress, '127.0.0.1');
  assert.equal(cfg.httpsPort, 443);
  assert.equal(cfg.httpPort, 80);
  assert.equal(cfg.tlsCert, path.join(tlsDir, 'tutti.local.pem'));
  assert.equal(cfg.tlsKey, path.join(tlsDir, 'tutti.local-key.pem'));
});

// L2-058 AC7: single elevated command combines firewall, hosts, and LocalMachine\Root CA trust; decline warns cleanly.
test('Install-TuttiElevatedSetup combines firewall, hosts and CA trust into one elevated step and warns on decline', { skip }, () => {
  const root = mkdtempSync(path.join(os.tmpdir(), 'tutti-win-elev-'));
  const log = path.join(root, 'calls.log');
  const hostsFile = path.join(root, 'hosts');
  writeFileSync(hostsFile, '127.0.0.1 localhost\n');
  const caCert = path.join(root, 'ca.pem');
  writeFileSync(caCert, 'dummy');

  const base = `
    $global:TuttiLog = ${psLit(log)}
    function global:Get-TuttiHostsPath { ${psLit(hostsFile)} }
    function global:Test-TuttiCaTrusted([string]$CaCertPath) { $false }
    function Start-Process {
      param($FilePath, $ArgumentList, $Verb, [switch]$Wait, [switch]$PassThru, $WindowStyle)
      if ($env:TUTTI_TEST_UAC -eq 'declined') { throw 'The operation was canceled by the user.' }
      $encoded = $ArgumentList[$ArgumentList.IndexOf('-EncodedCommand') + 1]
      Add-Content $global:TuttiLog "elevate $Verb"
      Set-Content "$global:TuttiLog.cmd" ([System.Text.Encoding]::Unicode.GetString([Convert]::FromBase64String($encoded)))
      [pscustomobject]@{ ExitCode = 0 }
    }
    . ${psLit(lib)}
    function Test-TuttiElevated { $false }
  `;

  const approved = runPs(`${base}; Install-TuttiElevatedSetup -NodePath 'C:\\Tutti\\Tutti.Node.exe' -HostName 'tutti.local' -CaCertPath ${psLit(caCert)}`);
  assert.equal(approved.status, 0, approved.stderr);
  assert.deepEqual(readFileSync(log, 'utf8').trim().split(/\r?\n/), ['elevate RunAs']);
  const cmd = readFileSync(`${log}.cmd`, 'utf8');
  assert.match(cmd, /New-NetFirewallRule -DisplayName 'Tutti mesh'/);
  assert.match(cmd, /127\.0\.0\.1 tutti\.local # Added by Tutti/);
  assert.match(cmd, /LocalMachine/);
  assert.match(cmd, /Root/);

  const declined = runPs(`${base}; Install-TuttiElevatedSetup -NodePath 'C:\\Tutti\\Tutti.Node.exe' -HostName 'tutti.local' -CaCertPath ${psLit(caCert)}`, { TUTTI_TEST_UAC: 'declined' });
  assert.equal(declined.status, 0, declined.stderr);
  assert.match(declined.stdout + declined.stderr, /administrator/i);
  assert.match(declined.stdout + declined.stderr, /tutti\.local/);
});

// L2-058 AC7: full sandboxed install.ps1 -App (with HTTPS and -NoHttps) and -Uninstall.
test('install.ps1 -App configures https://tutti.local, -NoHttps skips it, and -Uninstall cleans gateway and hosts while keeping data', { skip }, () => {
  const root = mkdtempSync(path.join(os.tmpdir(), 'tutti-win-full-'));
  const appDir = path.join(root, 'app');
  const dataDir = path.join(root, 'data');
  const hostsFile = path.join(root, 'hosts');
  const log = path.join(root, 'calls.log');
  mkdirSync(appDir, { recursive: true });
  writeFileSync(path.join(appDir, 'Tutti.Tray.exe'), '');
  writeFileSync(path.join(appDir, 'Tutti.Node.exe'), '');
  writeFileSync(hostsFile, '127.0.0.1 localhost\n');

  const stubs = `
    $global:TuttiLog = ${psLit(log)}
    $env:TUTTI_DATA_DIR = ${psLit(dataDir)}
    $env:TUTTI_HOSTS_FILE = ${psLit(hostsFile)}
    function global:Get-TuttiCurrentUser { 'PC\\ada' }
    function global:Test-TuttiCaTrusted([string]$CaCertPath) { $false }
    function global:Get-TuttiNodePath { ${psLit(process.execPath)} }
    function Register-ScheduledTask { param($TaskName, $Xml, [switch]$Force) Add-Content $global:TuttiLog "register $TaskName" }
    function Start-ScheduledTask { param($TaskName) Add-Content $global:TuttiLog "start $TaskName" }
    function Stop-ScheduledTask { param($TaskName) Add-Content $global:TuttiLog "stop $TaskName" }
    function Get-ScheduledTask { param($TaskName, $ErrorAction) Add-Content $global:TuttiLog "get $TaskName"; [pscustomobject]@{ TaskName = $TaskName } }
    function Unregister-ScheduledTask { param($TaskName, [switch]$Confirm) Add-Content $global:TuttiLog "unregister $TaskName" }
    function Invoke-WebRequest { param($Uri, $TimeoutSec, [switch]$UseBasicParsing) Add-Content $global:TuttiLog "health $Uri"; [pscustomobject]@{ StatusCode = 200 } }
    function global:Stop-TuttiTray { Add-Content $global:TuttiLog 'quit tray' }
    function global:Get-TuttiUserPath { 'C:\\Tools' }
    function global:Set-TuttiUserPath([string]$Value) { Add-Content $global:TuttiLog "user path $Value" }
    function New-NetFirewallRule { param($DisplayName, $Description, $Direction, $Protocol, $LocalPort, $RemoteAddress, $Program, $Action, $Profile) Add-Content $global:TuttiLog "fw-new $DisplayName" }
    function Remove-NetFirewallRule { param($DisplayName, $ErrorAction) Add-Content $global:TuttiLog "fw-remove $DisplayName" }
    function Get-NetFirewallRule { param($DisplayName, $ErrorAction) if ($env:TUTTI_TEST_RULE -eq 'present') { [pscustomobject]@{ DisplayName = $DisplayName } } }
    function Start-Process {
      param($FilePath, $ArgumentList, $Verb, [switch]$Wait, [switch]$PassThru, $WindowStyle)
      $encoded = $ArgumentList[$ArgumentList.IndexOf('-EncodedCommand') + 1]
      Add-Content $global:TuttiLog "elevate $Verb"
      Set-Content "$global:TuttiLog.cmd" ([System.Text.Encoding]::Unicode.GetString([Convert]::FromBase64String($encoded)))
      [pscustomobject]@{ ExitCode = 0 }
    }
    function global:Test-TuttiElevated { $false }
  `;

  const installed = runPs(`${stubs}; & ${psLit(installer)} -App ${psLit(appDir)}`);
  assert.equal(installed.status, 0, installed.stderr + installed.stdout);
  assert.ok(existsSync(path.join(dataDir, 'tls', 'ca.pem')));
  assert.ok(existsSync(path.join(dataDir, 'tls', 'tutti.local.pem')));
  assert.ok(existsSync(path.join(appDir, 'gateway', 'gateway.json')));
  assert.match(installed.stdout, /https:\/\/tutti\.local\//);
  const elevCmd = readFileSync(`${log}.cmd`, 'utf8');
  assert.match(elevCmd, /New-NetFirewallRule -DisplayName 'Tutti mesh'/);
  assert.match(elevCmd, /127\.0\.0\.1 tutti\.local # Added by Tutti/);

  // Simulate hosts file having Tutti's line, then uninstall.
  writeFileSync(hostsFile, '127.0.0.1 localhost\n127.0.0.1 tutti.local # Added by Tutti\n');
  const removed = runPs(`${stubs}; $env:TUTTI_APP_DIR = ${psLit(appDir)}; & ${psLit(installer)} -Uninstall`, { TUTTI_TEST_RULE: 'present' });
  assert.equal(removed.status, 0, removed.stderr + removed.stdout);
  assert.ok(!existsSync(path.join(appDir, 'gateway')), 'gateway folder removed on uninstall');
  assert.ok(existsSync(path.join(dataDir, 'tls', 'ca.pem')), 'user data and tls stay on uninstall');
  const uninstallCmd = readFileSync(`${log}.cmd`, 'utf8');
  assert.match(uninstallCmd, /Remove-NetFirewallRule -DisplayName 'Tutti mesh'/);
  assert.match(uninstallCmd, /Added by Tutti/);

  // -NoHttps skips gateway configuration.
  const noHttps = runPs(`${stubs}; & ${psLit(installer)} -App ${psLit(appDir)} -NoHttps`);
  assert.equal(noHttps.status, 0, noHttps.stderr + noHttps.stdout);
  assert.ok(!existsSync(path.join(appDir, 'gateway', 'gateway.json')));
});
