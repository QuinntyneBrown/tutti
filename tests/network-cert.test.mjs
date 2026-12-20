// Traces to: L2-075 (AC1-AC5: a certificate for the Mac's network name, served on port 7443), L2-058 (the gateway also answers the network name)
import { test, describe, before, after } from 'node:test';
import assert from 'node:assert/strict';
import { execFile, execFileSync } from 'node:child_process';
import { X509Certificate } from 'node:crypto';
import { chmodSync, mkdtempSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import tls from 'node:tls';
import { fileURLToPath } from 'node:url';
import { startGateway, configFromEnv } from '../scripts/lib/gateway.mjs';
import { pickAddress, readNetwork, NETWORK_CHECK_MS } from '../scripts/lib/network-cert.mjs';
import { listen } from './helpers.mjs';

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const caScript = path.join(repoRoot, 'installer/macos/local-ca.sh');
// The certificate is made with openssl from bash, as on the Mac; Windows has no /bin/bash.
const posixOnly = { skip: process.platform === 'win32' && 'needs /bin/bash and openssl' };
const SERVER_AUTH = '1.3.6.1.5.5.7.3.1';
const DAY = 24 * 60 * 60 * 1000;

/** A fresh local certificate authority, as the installer makes it (L2-058). */
function makeTlsDir() {
  const dir = mkdtempSync(path.join(os.tmpdir(), 'tutti-tls-'));
  execFileSync('bash', ['-c', 'source "$0"; ensure_local_ca "$1"', caScript, dir]);
  return dir;
}

/** Waits for a listener to have its port. */
const portOf = (server) =>
  new Promise((resolve) => (server.listening ? resolve(server.address().port) : server.once('listening', () => resolve(server.address().port))));

/**
 * curl on this Mac, trusting only Tutti's CA (in place of the keychain), with the name pointed at the listener.
 * Asynchronous: the gateway answers from this same process.
 */
function curl(url, port, dir) {
  const { hostname } = new URL(url);
  const args = ['-sS', '--max-time', '5', '--cacert', path.join(dir, 'ca.pem'),
    '--connect-to', `${hostname}:${port}:127.0.0.1:${port}`, '-o', '/dev/null', '-w', '%{http_code}', url];
  return new Promise((resolve) =>
    execFile('curl', args, { encoding: 'utf8' }, (err, stdout, stderr) => resolve({ status: err?.code ?? 0, code: stdout.trim(), error: stderr.trim() })),
  );
}

/** The certificate the listener serves for a name. */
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

async function eventually(check, timeoutMs = 5000) {
  const until = Date.now() + timeoutMs;
  for (;;) {
    if (await check()) return;
    if (Date.now() > until) throw new Error('timed out');
    await new Promise((r) => setTimeout(r, 50));
  }
}

describe('the certificate for the Mac\u2019s network name', posixOnly, () => {
  let api;
  let dir;
  let network;
  let gw;
  let port;

  before(async () => {
    api = await listen((req, res) => {
      res.writeHead(req.url === '/api/ping' ? 200 : 404);
      res.end();
    });
    dir = makeTlsDir();
    network = { name: 'quinns-mac', address: '192.168.1.24' };
    gw = startGateway(
      { ...configFromEnv({}), apiUrl: `http://127.0.0.1:${api.port}`, publicHostname: 'tutti.local', upstreamHost: `127.0.0.1:${api.port}`,
        httpsPort: 0, httpPort: 0, networkPort: 0, tlsDir: dir, caScript, networkCheckMs: 50 },
      { readNetwork: () => network },
    );
    port = await portOf(gw.networkServer);
  });

  after(async () => {
    gw.stop();
    await api.close();
  });

  // L2-075 AC1
  test('https://<name>.local:7443 answers on this Mac, trusted without -k', async () => {
    const res = await curl(`https://quinns-mac.local:${port}/api/ping`, port, dir);
    assert.equal(res.error, '');
    assert.equal(res.code, '200');
  });

  // L2-075 AC2
  test('the certificate names tutti.local, the network name and the address, for serverAuth, for at most 825 days', async () => {
    const cert = await servedCertificate(port, 'quinns-mac.local');
    const names = cert.subjectAltName.split(', ');
    assert.ok(names.includes('DNS:tutti.local'), cert.subjectAltName);
    assert.ok(names.includes('DNS:quinns-mac.local'), cert.subjectAltName);
    assert.ok(names.includes('IP Address:192.168.1.24'), cert.subjectAltName);
    assert.deepEqual(cert.keyUsage, [SERVER_AUTH]);
    assert.ok(new Date(cert.validTo) - new Date(cert.validFrom) <= 825 * DAY);
    assert.equal(cert.publicKey.asymmetricKeyDetails.modulusLength, 2048);
    assert.ok(cert.verify(new X509Certificate(readFileSync(path.join(dir, 'ca.pem'))).publicKey), 'issued by Tutti\u2019s local CA');
  });

  test('https://<address>:7443 answers too', async () => {
    assert.equal((await curl(`https://192.168.1.24:${port}/api/ping`, port, dir)).code, '200');
  });

  test('tutti.local stays on its own port: the network listener refuses other names', async () => {
    const res = await curl(`https://tutti.local:${port}/api/ping`, port, dir);
    assert.equal(res.code, '421');
  });

  test('tutti.local is served the same certificate, without a restart', async () => {
    const https = await portOf(gw.httpsServer);
    const cert = await servedCertificate(https, 'tutti.local');
    assert.ok(cert.subjectAltName.includes('DNS:quinns-mac.local'));
  });

  // L2-075 AC3
  test('a new name is served within the check interval, with a certificate that names it', async () => {
    network = { ...network, name: 'studio-mac' };
    await eventually(async () => (await curl(`https://studio-mac.local:${port}/api/ping`, port, dir)).code === '200');
    const cert = await servedCertificate(port, 'studio-mac.local');
    assert.ok(cert.subjectAltName.split(', ').includes('DNS:studio-mac.local'), cert.subjectAltName);
    assert.ok(!cert.subjectAltName.includes('quinns-mac'), 'the old name is gone');
  });

  // L2-075 AC4
  test('a new address is served within the check interval, with a certificate that names it', async () => {
    network = { ...network, address: '192.168.1.31' };
    await eventually(async () => (await curl(`https://192.168.1.31:${port}/api/ping`, port, dir)).code === '200');
    const cert = await servedCertificate(port, 'studio-mac.local');
    assert.ok(cert.subjectAltName.split(', ').includes('IP Address:192.168.1.31'), cert.subjectAltName);
  });

  test('a change is checked for at least once a minute in production', () => {
    assert.ok(NETWORK_CHECK_MS <= 60_000);
    assert.equal(configFromEnv({}).networkCheckMs, NETWORK_CHECK_MS);
    assert.equal(configFromEnv({}).networkPort, 7443);
    assert.equal(configFromEnv({ TUTTI_NETWORK_PORT: '8443' }).networkPort, 8443);
  });
});

// L2-075 AC5
test('a certificate that expires in 29 days is issued again when the gateway starts', posixOnly, async () => {
  const api = await listen((req, res) => res.end());
  const dir = makeTlsDir();
  const ext = path.join(dir, 'old.ext');
  writeFileSync(ext, 'basicConstraints=CA:FALSE\nextendedKeyUsage=serverAuth\nsubjectAltName=DNS:tutti.local,DNS:quinns-mac.local,IP:192.168.1.24\n');
  execFileSync('openssl', ['req', '-newkey', 'rsa:2048', '-nodes', '-sha256', '-subj', '/CN=tutti.local',
    '-keyout', path.join(dir, 'network-key.pem'), '-out', path.join(dir, 'old.csr')], { stdio: 'ignore' });
  execFileSync('openssl', ['x509', '-req', '-sha256', '-days', '29', '-in', path.join(dir, 'old.csr'), '-CA', path.join(dir, 'ca.pem'),
    '-CAkey', path.join(dir, 'ca-key.pem'), '-CAcreateserial', '-extfile', ext, '-out', path.join(dir, 'network.pem')], { stdio: 'ignore' });
  const old = new X509Certificate(readFileSync(path.join(dir, 'network.pem')));
  assert.ok(new Date(old.validTo) - Date.now() < 30 * DAY);

  const gw = startGateway(
    { ...configFromEnv({}), apiUrl: `http://127.0.0.1:${api.port}`, publicHostname: 'tutti.local', upstreamHost: `127.0.0.1:${api.port}`,
      httpsPort: 0, httpPort: 0, networkPort: 0, tlsDir: dir, caScript, networkCheckMs: 60_000 },
    { readNetwork: () => ({ name: 'quinns-mac', address: '192.168.1.24' }) },
  );
  try {
    const cert = await servedCertificate(await portOf(gw.networkServer), 'quinns-mac.local');
    assert.ok(new Date(cert.validTo) - Date.now() > 800 * DAY, cert.validTo);
    assert.notEqual(cert.serialNumber, old.serialNumber);
  } finally {
    gw.stop();
    await api.close();
  }
});

describe('reading the Mac\u2019s network name and address', () => {
  test('the name is the Bonjour local host name, in lower case', posixOnly, () => {
    const bin = mkdtempSync(path.join(os.tmpdir(), 'tutti-shims-'));
    mkdirSync(bin, { recursive: true });
    writeFileSync(path.join(bin, 'scutil'), '#!/bin/bash\n[ "$1 $2" = "--get LocalHostName" ] && echo Quinns-Mac\n');
    chmodSync(path.join(bin, 'scutil'), 0o755);
    const found = readNetwork({ path: `${bin}:/usr/bin:/bin`, interfaces: () => ({ en0: [{ family: 'IPv4', address: '192.168.1.24', internal: false }] }) });
    assert.deepEqual(found, { name: 'quinns-mac', address: '192.168.1.24' });
  });

  test('the address is the home network IPv4 address, Wi-Fi or Ethernet first', () => {
    const v4 = (address, internal = false) => ({ family: 'IPv4', address, internal });
    assert.equal(pickAddress({ lo0: [v4('127.0.0.1', true)], utun3: [v4('100.64.0.2')], en1: [v4('10.0.0.7')], en0: [v4('192.168.1.24')] }), '192.168.1.24');
    assert.equal(pickAddress({ utun3: [v4('100.64.0.2')], bridge0: [v4('172.16.4.1')] }), '172.16.4.1');
    assert.equal(pickAddress({ en0: [{ family: 'IPv6', address: 'fe80::1', internal: false }], utun3: [v4('100.64.0.2')] }), null);
    assert.equal(pickAddress({ en0: [v4('8.8.8.8')] }), null);
  });
});

describe('the installed gateway', posixOnly, () => {
  const lib = path.join(repoRoot, 'installer/macos/launchd.sh');
  const plist = execFileSync('bash', ['-c', 'source "$0"; render_gateway_plist "$@"', lib, '/Users/me/Library/Application Support/Tutti', '/Users/me/Library/Logs/Tutti', 'tutti.local', '7700', '/opt/homebrew/bin/node'], { encoding: 'utf8' });
  const env = (name) => new RegExp(`<key>${name}</key>\\s*<string>([^<]*)</string>`).exec(plist)?.[1];

  test('serves the network name on port 7443 from the certificate it keeps in the TLS folder', () => {
    assert.equal(env('TUTTI_NETWORK_PORT'), '7443');
    assert.equal(env('TUTTI_TLS_DIR'), '/Users/me/Library/Application Support/Tutti/tls');
    assert.equal(env('TUTTI_CA_SCRIPT'), '/Users/me/Library/Application Support/Tutti/gateway/local-ca.sh');
    assert.equal(env('TUTTI_HTTPS_PORT'), '443');
  });
});
