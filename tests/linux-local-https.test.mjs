// Traces to: L2-058 AC1, AC2, AC9, AC10 (Linux local HTTPS at https://tutti.local)
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync, spawnSync } from 'node:child_process';
import { X509Certificate } from 'node:crypto';
import { chmodSync, existsSync, mkdirSync, mkdtempSync, readFileSync, statSync, writeFileSync } from 'node:fs';
import http from 'node:http';
import https from 'node:https';
import net from 'node:net';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { startGateway } from '../scripts/lib/gateway.mjs';
import { listen } from './helpers.mjs';

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const lib = path.join(repoRoot, 'installer/linux/lib.sh');
const installer = path.join(repoRoot, 'installer/linux/install.sh');
const posixOnly = { skip: process.platform === 'win32' && 'needs POSIX bash and openssl' };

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

// L2-058 AC9: Linux local CA + server certificate, permissions, renewal, and live TLS with gateway.mjs.
test('ensure_linux_local_cert creates a local CA and server cert with mode 600 keys, renews expiring certs, and works with gateway.mjs', posixOnly, async () => {
  const root = mkdtempSync(path.join(os.tmpdir(), 'tutti-linux-tls-'));
  const tlsDir = path.join(root, 'tls');

  const call = (fn, ...args) =>
    execFileSync('bash', ['-c', `source "$0"; ${fn} "$@"`, lib, ...args], { encoding: 'utf8' });

  call('ensure_linux_local_cert', tlsDir, 'tutti.local');

  const caPem = readFileSync(path.join(tlsDir, 'ca.pem'));
  const certPem = readFileSync(path.join(tlsDir, 'tutti.local.pem'));
  assert.equal(statSync(tlsDir).mode & 0o777, 0o700);
  assert.equal(statSync(path.join(tlsDir, 'ca-key.pem')).mode & 0o777, 0o600);
  assert.equal(statSync(path.join(tlsDir, 'tutti.local-key.pem')).mode & 0o777, 0o600);

  const ca = new X509Certificate(caPem);
  const leaf = new X509Certificate(certPem);
  assert.equal(ca.ca, true);
  assert.match(ca.subject, /CN=Tutti Local CA/);
  assert.equal(leaf.ca, false);
  assert.equal(leaf.subjectAltName, 'DNS:tutti.local');
  assert.equal(leaf.checkIssued(ca), true);
  assert.equal(leaf.verify(ca.publicKey), true);
  assert.equal(leaf.publicKey.asymmetricKeyType, 'rsa');
  assert.equal(leaf.publicKey.asymmetricKeyDetails.modulusLength, 2048);
  const days = (Date.parse(leaf.validTo) - Date.parse(leaf.validFrom)) / (24 * 60 * 60 * 1000);
  assert.ok(days > 800 && days <= 826, `validity ${days} days must be <= 825 days`);

  // Second call reuses existing CA and server cert.
  call('ensure_linux_local_cert', tlsDir, 'tutti.local');
  assert.equal(new X509Certificate(readFileSync(path.join(tlsDir, 'ca.pem'))).fingerprint256, ca.fingerprint256);
  assert.equal(new X509Certificate(readFileSync(path.join(tlsDir, 'tutti.local.pem'))).serialNumber, leaf.serialNumber);

  // Renews a certificate expiring within 30 days while preserving the CA.
  execFileSync('bash', ['-c', 'source "$0"; TUTTI_CERT_DAYS=10 ensure_linux_local_cert "$1" "$2" --force', lib, tlsDir, 'tutti.local']);
  const shortLeaf = new X509Certificate(readFileSync(path.join(tlsDir, 'tutti.local.pem')));
  call('ensure_linux_local_cert', tlsDir, 'tutti.local');
  const renewed = new X509Certificate(readFileSync(path.join(tlsDir, 'tutti.local.pem')));
  assert.equal(new X509Certificate(readFileSync(path.join(tlsDir, 'ca.pem'))).fingerprint256, ca.fingerprint256);
  assert.notEqual(renewed.serialNumber, shortLeaf.serialNumber);
  assert.ok((Date.parse(renewed.validTo) - Date.now()) / (24 * 60 * 60 * 1000) > 800);

  // End-to-end TLS check with real gateway.mjs.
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
      headers: { host: 'evil.local' },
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
});

// L2-058 AC9: gateway systemd unit runs as signed-in user with only CAP_NET_BIND_SERVICE on 127.0.0.1.
test('render_tutti_gateway_unit runs gateway.mjs as the user with CAP_NET_BIND_SERVICE and loopback bind', posixOnly, () => {
  const unit = execFileSync(
    'bash',
    ['-c', 'source "$0"; render_tutti_gateway_unit "$@"', lib,
      '/home/ada/.local/lib/tutti-node', '/home/ada/.local/share/tutti/tls', 'tutti.local', '7700', '/usr/bin/node', 'ada', 'ada'],
    { encoding: 'utf8' },
  );
  assert.match(unit, /^User=ada$/m);
  assert.match(unit, /^Group=ada$/m);
  assert.match(unit, /^AmbientCapabilities=CAP_NET_BIND_SERVICE$/m);
  assert.match(unit, /^CapabilityBoundingSet=CAP_NET_BIND_SERVICE$/m);
  assert.match(unit, /^NoNewPrivileges=yes$/m);
  assert.match(unit, /^ExecStart="\/usr\/bin\/node" "\/home\/ada\/\.local\/lib\/tutti-node\/gateway\/gateway\.mjs"$/m);
  assert.match(unit, /^Environment="TUTTI_PUBLIC_HOSTNAME=tutti\.local"$/m);
  assert.match(unit, /^Environment="TUTTI_UPSTREAM_HOST=127\.0\.0\.1:7700"$/m);
  assert.match(unit, /^Environment="TUTTI_API_URL=http:\/\/127\.0\.0\.1:7700"$/m);
  assert.match(unit, /^Environment="TUTTI_GATEWAY_BIND=127\.0\.0\.1"$/m);
  assert.match(unit, /^Environment="TUTTI_HTTPS_PORT=443"$/m);
  assert.match(unit, /^Environment="TUTTI_HTTP_PORT=80"$/m);
  assert.match(unit, /^Environment="TUTTI_TLS_CERT=\/home\/ada\/\.local\/share\/tutti\/tls\/tutti\.local\.pem"$/m);
  assert.match(unit, /^Environment="TUTTI_TLS_KEY=\/home\/ada\/\.local\/share\/tutti\/tls\/tutti\.local-key\.pem"$/m);
  assert.match(unit, /^Restart=always$/m);
  assert.match(unit, /^RestartSec=2$/m);
});

// L2-058 AC9, AC10: hosts file update and uninstall cleanup preserve unrelated lines.
test('update_hosts_content and remove_hosts_content manage only Tutti-marked entries', posixOnly, () => {
  const initial = '# header\n127.0.0.1 localhost\n10.0.0.5 printer.local\n';
  const once = execFileSync('bash', ['-c', 'source "$0"; update_hosts_content "$1"', lib, 'tutti.local'], { input: initial, encoding: 'utf8' });
  assert.equal(once, '# header\n127.0.0.1 localhost\n10.0.0.5 printer.local\n127.0.0.1 tutti.local # Added by Tutti\n');
  const twice = execFileSync('bash', ['-c', 'source "$0"; update_hosts_content "$1"', lib, 'tutti.local'], { input: once, encoding: 'utf8' });
  assert.equal(twice, once);
  const changed = execFileSync('bash', ['-c', 'source "$0"; update_hosts_content "$1"', lib, 'tutti-dev.local'], { input: twice, encoding: 'utf8' });
  assert.equal(changed, '# header\n127.0.0.1 localhost\n10.0.0.5 printer.local\n127.0.0.1 tutti-dev.local # Added by Tutti\n');
  const removed = execFileSync('bash', ['-c', 'source "$0"; remove_hosts_content', lib], { input: changed, encoding: 'utf8' });
  assert.equal(removed, initial);
  const manual = execFileSync('bash', ['-c', 'source "$0"; update_hosts_content "$1"', lib, 'tutti.local'], { input: '127.0.0.1 tutti.local\n', encoding: 'utf8' });
  assert.equal(manual, '127.0.0.1 tutti.local\n');
});

/** Sandboxed Linux environment with fake systemctl, sudo, update-ca-certificates and certutil. */
function linuxSandbox({ sudoMode = 'allow' } = {}) {
  const root = mkdtempSync(path.join(os.tmpdir(), 'tutti-linux-https-'));
  const home = path.join(root, 'home');
  const app = path.join(root, 'app');
  const shims = path.join(root, 'shims');
  const sysDir = path.join(root, 'etc-systemd');
  const caDir = path.join(root, 'etc-ca');
  const hostsFile = path.join(root, 'etc-hosts');
  const log = path.join(root, 'calls.log');
  mkdirSync(home, { recursive: true });
  mkdirSync(app, { recursive: true });
  mkdirSync(shims, { recursive: true });
  mkdirSync(sysDir, { recursive: true });
  mkdirSync(caDir, { recursive: true });
  writeFileSync(hostsFile, '127.0.0.1 localhost\n');
  writeFileSync(path.join(app, 'Tutti.Node'), '#!/bin/sh\nexit 0\n', { mode: 0o755 });
  writeFileSync(path.join(app, 'tutti'), '#!/bin/sh\necho 0.1.99\n', { mode: 0o755 });

  const shim = (name, body) => {
    const file = path.join(shims, name);
    writeFileSync(file, `#!/bin/sh\n${body}\n`);
    chmodSync(file, 0o755);
  };
  shim('systemctl', `echo "systemctl $*" >> "${log}"\nif [ "$1" = "--user" ] && [ "$2" = "is-active" ]; then echo active; fi\nif [ "$1" = "is-active" ]; then echo active; fi\nexit 0`);
  shim('update-ca-certificates', `echo "update-ca-certificates $*" >> "${log}"\nexit 0`);
  shim('certutil', `echo "certutil $*" >> "${log}"\nexit 0`);
  shim('node', `echo "v24.0.0"`);
  if (sudoMode === 'allow') {
    shim('sudo', `echo "sudo $*" >> "${log}"\nif [ "$1" = "-n" ] && [ "$2" = "true" ]; then exit 0; fi\nexec "$@"`);
  } else {
    shim('sudo', `echo "sudo-denied $*" >> "${log}"\nexit 1`);
  }

  const env = {
    ...process.env,
    HOME: home,
    XDG_CONFIG_HOME: path.join(home, '.config'),
    XDG_DATA_HOME: path.join(home, '.local/share'),
    PATH: `${shims}:/usr/bin:/bin`,
    TUTTI_ACTIVE_TIMEOUT: '1',
    TUTTI_HOSTS_FILE: hostsFile,
    TUTTI_SYSTEMD_DIR: sysDir,
    TUTTI_CA_TRUST_DIR: caDir,
    TUTTI_SUDO_CMD: path.join(shims, 'sudo'),
    TUTTI_ALLOW_SUDO: sudoMode === 'allow' ? '1' : '0',
  };
  const run = (...args) => spawnSync('bash', [installer, ...args], { env, encoding: 'utf8' });
  const calls = () => (existsSync(log) ? readFileSync(log, 'utf8').trim().split('\n') : []);
  return { root, home, app, sysDir, caDir, hostsFile, run, calls };
}

// L2-058 AC9, AC10: full Linux install, NSS + system CA trust, gateway service, and clean uninstall.
test('install.sh --app sets up https://tutti.local, NSS and system CA trust, gateway unit and hosts; --uninstall cleans them while keeping data', posixOnly, () => {
  const s = linuxSandbox({ sudoMode: 'allow' });
  const installed = s.run('--app', s.app);
  assert.equal(installed.status, 0, installed.stderr + installed.stdout);

  const tlsDir = path.join(s.home, '.local/share/tutti/tls');
  assert.ok(existsSync(path.join(tlsDir, 'ca.pem')));
  assert.ok(existsSync(path.join(tlsDir, 'tutti.local.pem')));
  assert.ok(existsSync(path.join(s.app, 'gateway/gateway.mjs')));
  assert.ok(existsSync(path.join(s.sysDir, 'tutti-gateway.service')));
  assert.ok(existsSync(path.join(s.caDir, 'tutti-local-ca.crt')));
  assert.match(readFileSync(s.hostsFile, 'utf8'), /^127\.0\.0\.1 tutti\.local # Added by Tutti$/m);
  assert.ok(s.calls().some((c) => c.startsWith('certutil ') && c.includes('Tutti Local CA')));
  assert.ok(s.calls().some((c) => c.startsWith('update-ca-certificates')));
  assert.ok(s.calls().includes('systemctl enable tutti-gateway.service'));
  assert.ok(s.calls().includes('systemctl restart tutti-gateway.service'));
  assert.match(installed.stdout, /https:\/\/tutti\.local\//);

  const removed = s.run('--uninstall');
  assert.equal(removed.status, 0, removed.stderr + removed.stdout);
  assert.ok(!existsSync(path.join(s.sysDir, 'tutti-gateway.service')));
  assert.ok(!existsSync(path.join(s.caDir, 'tutti-local-ca.crt')));
  assert.ok(!existsSync(path.join(s.app, 'gateway')));
  assert.equal(readFileSync(s.hostsFile, 'utf8'), '127.0.0.1 localhost\n');
  assert.ok(existsSync(path.join(tlsDir, 'ca.pem')), 'user data and tls stay on uninstall');
});

// L2-058 AC10: when sudo is unavailable or declined, node still starts and exact sudo command is printed.
test('install.sh succeeds with warning and exact sudo command when elevation is unavailable, and --no-https skips HTTPS', posixOnly, () => {
  const denied = linuxSandbox({ sudoMode: 'deny' });
  const res = denied.run('--app', denied.app);
  assert.equal(res.status, 0, res.stderr + res.stdout);
  assert.ok(existsSync(path.join(denied.home, '.config/systemd/user/tutti-node.service')));
  assert.match(res.stdout + res.stderr, /sudo/i);
  assert.match(res.stdout + res.stderr, /tutti-gateway\.service/);

  const noHttps = linuxSandbox({ sudoMode: 'allow' });
  const skipped = noHttps.run('--app', noHttps.app, '--no-https');
  assert.equal(skipped.status, 0, skipped.stderr + skipped.stdout);
  assert.ok(!existsSync(path.join(noHttps.home, '.local/share/tutti/tls/ca.pem')));
  assert.ok(!existsSync(path.join(noHttps.sysDir, 'tutti-gateway.service')));
  assert.equal(readFileSync(noHttps.hostsFile, 'utf8'), '127.0.0.1 localhost\n');
});
