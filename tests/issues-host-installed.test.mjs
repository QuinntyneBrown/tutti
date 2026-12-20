// Traces to: L2-002 AC5 (the installed gateway serves issues.tutti.local), L2-003 AC5 (the installed sync agent)
import { test, describe, before, after } from 'node:test';
import assert from 'node:assert/strict';
import { execFile, execFileSync, spawnSync } from 'node:child_process';
import { X509Certificate } from 'node:crypto';
import { chmodSync, existsSync, mkdirSync, mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import tls from 'node:tls';
import { fileURLToPath } from 'node:url';
import { startGateway, configFromEnv } from '../scripts/lib/gateway.mjs';
import { listen, makeSite } from './helpers.mjs';

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const caScript = path.join(repoRoot, 'installer/macos/local-ca.sh');
const syncScript = path.join(repoRoot, 'scripts/sync-issues.sh');
// The installer, the certificate and the sync script run under /bin/bash with openssl; Windows has neither.
const posixOnly = { skip: process.platform === 'win32' && 'needs /bin/bash and openssl' };

const key = (plist, name) => new RegExp(`<key>${name}</key>\\s*(<(?:true|false)/>|<(\\w+)>[^<]*</\\2>)`).exec(plist)?.[1];
const env = (plist, name) => new RegExp(`<key>${name}</key>\\s*<string>([^<]*)</string>`).exec(plist)?.[1];
const strings = (plist, name) => {
  const block = new RegExp(`<key>${name}</key>\\s*<array>([\\s\\S]*?)</array>`).exec(plist)?.[1] ?? '';
  return [...block.matchAll(/<string>([^<]*)<\/string>/g)].map((m) => m[1]);
};

describe('scripts/sync-issues.sh --target', posixOnly, () => {
  const target = (extra) =>
    execFileSync('bash', [syncScript, '--target'], { encoding: 'utf8', env: { PATH: '/usr/bin:/bin', ...extra } }).trim();

  // L2-002 AC5: the installer, the sync agent and the Git hooks name the same folder.
  test('prints TUTTI_ISSUES_SITE_DIR when it is set', () => {
    assert.equal(target({ HOME: '/Users/me', TUTTI_ISSUES_SITE_DIR: '/srv/site' }), '/srv/site');
  });

  test('prints the folder in the home folder otherwise, and publishes nothing', () => {
    const home = mkdtempSync(path.join(os.tmpdir(), 'tutti-home-'));
    assert.equal(target({ HOME: home }), path.join(home, '.local/share/tutti-host/data/issues-site'));
    assert.ok(!existsSync(path.join(home, '.local')), 'nothing is published');
  });
});

/** A HOME and PATH where dotnet, npm, swiftc and launchctl are shims that log their arguments. */
function sandbox() {
  const dir = mkdtempSync(path.join(os.tmpdir(), 'tutti-issues-host-'));
  const home = path.join(dir, 'home');
  const bin = path.join(dir, 'shims');
  const log = path.join(dir, 'calls.log');
  mkdirSync(home, { recursive: true });
  mkdirSync(bin);
  const shim = (name, body = '') => {
    writeFileSync(path.join(bin, name), `#!/bin/bash\necho "${name} $*" >> "${log}"\n${body}\n`);
    chmodSync(path.join(bin, name), 0o755);
  };
  shim('dotnet');
  shim('npm');
  shim('uname', 'if [ "$1" = "-m" ]; then echo arm64; else echo Darwin; fi');
  shim('launchctl', 'if [ "$1" = "print" ]; then echo "state = running"; fi');
  const run = (script, ...args) =>
    spawnSync('/bin/bash', [path.join(repoRoot, 'installer/macos', script), ...args], {
      encoding: 'utf8',
      env: { HOME: home, PATH: `${bin}:/usr/bin:/bin`, TUTTI_INSTALL_WAIT: '1' },
    });
  const calls = () => (existsSync(log) ? readFileSync(log, 'utf8').trim().split('\n') : []);
  const agents = path.join(home, 'Library/LaunchAgents');
  const plist = (label) => readFileSync(path.join(agents, `${label}.plist`), 'utf8');
  return { home, agents, plist, run, calls, uid: execFileSync('id', ['-u'], { encoding: 'utf8' }).trim() };
}

describe('install.sh on a Mac', posixOnly, () => {
  let box;
  let res;
  let site;

  before(() => {
    box = sandbox();
    res = box.run('install.sh', '--skip-build');
    site = path.join(box.home, '.local/share/tutti-host/data/issues-site');
  });

  // L2-002 AC5
  test('the installed gateway serves issues.tutti.local from the published site', () => {
    assert.equal(res.status, 0, res.stderr);
    const gateway = box.plist('to.tutti.gateway');
    assert.equal(env(gateway, 'TUTTI_ISSUES_HOSTNAME'), 'issues.tutti.local');
    assert.equal(env(gateway, 'TUTTI_ISSUES_ROOT'), site);
    assert.ok(existsSync(path.join(site, 'tools/issues-viewer/index.html')), 'the site is published once at install');
    assert.ok(existsSync(path.join(site, '.deployed-at')));
    assert.match(res.stdout, /https:\/\/issues\.tutti\.local\//);
  });

  // L2-002 AC5
  test('issues.tutti.local is published over Bonjour as this Mac\u2019s loopback, beside tutti.local', () => {
    const issues = box.plist('to.tutti.issues-mdns');
    assert.equal(env(issues, 'Label'), 'to.tutti.issues-mdns');
    assert.deepEqual(strings(issues, 'ProgramArguments'), ['/usr/bin/dns-sd', '-P', 'Tutti Issues', '_https._tcp', 'local', '443', 'issues.tutti.local', '127.0.0.1']);
    assert.equal(key(issues, 'KeepAlive'), '<true/>');
    assert.deepEqual(strings(box.plist('to.tutti.mdns'), 'ProgramArguments'), ['/usr/bin/dns-sd', '-P', 'Tutti', '_https._tcp', 'local', '443', 'tutti.local', '127.0.0.1']);
    assert.ok(box.calls().includes(`launchctl bootstrap gui/${box.uid} ${path.join(box.agents, 'to.tutti.issues-mdns.plist')}`));
  });

  // L2-003 AC5
  test('to.tutti.issues-sync republishes the site when an issue, the journeys or the viewer change', () => {
    const sync = box.plist('to.tutti.issues-sync');
    assert.equal(env(sync, 'Label'), 'to.tutti.issues-sync');
    assert.deepEqual(strings(sync, 'ProgramArguments'), ['/bin/bash', syncScript, '--quiet']);
    assert.equal(env(sync, 'TUTTI_ISSUES_SITE_DIR'), site);
    assert.deepEqual(strings(sync, 'WatchPaths'), [
      path.join(repoRoot, 'docs/issues'),
      path.join(repoRoot, 'docs/journeys.md'),
      path.join(repoRoot, 'tools/issues-viewer'),
    ]);
    assert.equal(key(sync, 'ThrottleInterval'), '<integer>1</integer>');
    assert.equal(key(sync, 'LimitLoadToSessionType'), '<string>Aqua</string>');
    assert.equal(env(sync, 'StandardErrorPath'), path.join(box.home, 'Library/Logs/Tutti/issues-sync.log'));
    assert.ok(box.calls().includes(`launchctl bootstrap gui/${box.uid} ${path.join(box.agents, 'to.tutti.issues-sync.plist')}`));
  });

  // L2-003 AC5
  test('uninstall.sh removes both agents and keeps the published site', () => {
    const out = box.run('uninstall.sh');
    assert.equal(out.status, 0, out.stderr);
    for (const label of ['to.tutti.issues-mdns', 'to.tutti.issues-sync']) {
      assert.ok(box.calls().includes(`launchctl bootout gui/${box.uid}/${label}`), label);
      assert.ok(!existsSync(path.join(box.agents, `${label}.plist`)), label);
    }
    assert.ok(existsSync(path.join(site, '.deployed-at')), 'the site stays');
  });
});

test('install.sh --no-https serves no issues host', posixOnly, () => {
  const box = sandbox();
  const res = box.run('install.sh', '--skip-build', '--no-https');
  assert.equal(res.status, 0, res.stderr);
  assert.ok(!existsSync(path.join(box.agents, 'to.tutti.issues-mdns.plist')));
  assert.ok(!existsSync(path.join(box.agents, 'to.tutti.issues-sync.plist')));
});

/** A fresh local certificate authority, as the installer makes it. */
function makeTlsDir() {
  const dir = mkdtempSync(path.join(os.tmpdir(), 'tutti-tls-'));
  execFileSync('bash', ['-c', 'source "$0"; ensure_local_ca "$1"', caScript, dir]);
  return dir;
}

const portOf = (server) =>
  new Promise((resolve) => (server.listening ? resolve(server.address().port) : server.once('listening', () => resolve(server.address().port))));

/** curl trusting only Tutti's CA, with the name pointed at the listener. */
function curl(url, port, dir) {
  const { hostname } = new URL(url);
  const args = ['-sS', '--max-time', '5', '--cacert', path.join(dir, 'ca.pem'),
    '--connect-to', `${hostname}:${port}:127.0.0.1:${port}`, '-o', '/dev/null', '-w', '%{http_code}', url];
  return new Promise((resolve) =>
    execFile('curl', args, { encoding: 'utf8' }, (err, stdout, stderr) => resolve({ code: stdout.trim(), error: stderr.trim() })),
  );
}

function servedCertificate(port, servername) {
  return new Promise((resolve, reject) => {
    const socket = tls.connect({ host: '127.0.0.1', port, servername, rejectUnauthorized: false }, () => {
      const cert = socket.getPeerX509Certificate();
      socket.end();
      resolve(cert);
    });
    socket.on('error', reject);
  });
}

describe('the installed gateway\u2019s certificate for issues.tutti.local', posixOnly, () => {
  const network = { name: 'my-mac', address: '192.168.1.24' };
  let api;
  let site;

  before(async () => {
    api = await listen((req, res) => res.end());
    site = await makeSite({ 'tools/issues-viewer/index.html': '<!DOCTYPE html>issues', 'docs/issues/001-a.md': '# 001 — A' });
  });
  after(() => api.close());

  const start = (dir) =>
    startGateway(
      { ...configFromEnv({}), apiUrl: `http://127.0.0.1:${api.port}`, publicHostname: 'tutti.local', upstreamHost: `127.0.0.1:${api.port}`,
        httpsPort: 0, httpPort: 0, networkPort: 0, tlsDir: dir, caScript, networkCheckMs: 60_000,
        issuesHostname: 'issues.tutti.local', issuesRoot: site },
      { readNetwork: () => network },
    );

  // L2-002 AC5
  test('https://issues.tutti.local answers with a certificate from Tutti\u2019s authority that names it', async () => {
    const dir = makeTlsDir();
    const gw = start(dir);
    try {
      const port = await portOf(gw.httpsServer);
      const res = await curl(`https://issues.tutti.local:${port}/__tutti_host/health`, port, dir);
      assert.equal(res.error, '');
      assert.equal(res.code, '200');
      const cert = await servedCertificate(port, 'issues.tutti.local');
      assert.ok(cert.subjectAltName.split(', ').includes('DNS:issues.tutti.local'), cert.subjectAltName);
      assert.ok(cert.subjectAltName.split(', ').includes('DNS:tutti.local'), cert.subjectAltName);
      assert.ok(cert.verify(new X509Certificate(readFileSync(path.join(dir, 'ca.pem'))).publicKey));
      assert.equal((await curl(`https://tutti.local:${port}/`, port, dir)).error, '', 'tutti.local is still trusted');
    } finally {
      gw.stop();
    }
  });

  // L2-002 AC5
  test('a certificate kept from before, without the issues name, is issued again when the gateway starts', async () => {
    const dir = makeTlsDir();
    execFileSync('bash', ['-c', 'source "$0"; issue_network_cert "$@"', caScript, dir, 'tutti.local', network.name, network.address]);
    const old = new X509Certificate(readFileSync(path.join(dir, 'network.pem')));
    assert.ok(!old.subjectAltName.includes('issues.tutti.local'));
    const gw = start(dir);
    try {
      const cert = await servedCertificate(await portOf(gw.httpsServer), 'issues.tutti.local');
      assert.notEqual(cert.serialNumber, old.serialNumber);
      assert.ok(cert.subjectAltName.split(', ').includes('DNS:issues.tutti.local'), cert.subjectAltName);
      assert.ok(cert.subjectAltName.split(', ').includes('DNS:my-mac.local'), cert.subjectAltName);
    } finally {
      gw.stop();
    }
  });
});
