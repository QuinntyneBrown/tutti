// Traces to: L2-077 (AC2, AC3: the certificate authority over plain HTTP, and nothing else), L2-076 (the home network only while the switch is on)
import { test, describe, before, after, beforeEach } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { X509Certificate, createHash } from 'node:crypto';
import { mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import http from 'node:http';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { startGateway, configFromEnv } from '../scripts/lib/gateway.mjs';
import { listen } from './helpers.mjs';

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const caScript = path.join(repoRoot, 'installer/macos/local-ca.sh');
const posixOnly = { skip: process.platform === 'win32' && 'needs /bin/bash and openssl' };

const INTERFACES = {
  lo0: [{ family: 'IPv4', address: '127.0.0.1', netmask: '255.0.0.0', cidr: '127.0.0.1/8', internal: true }],
  en0: [{ family: 'IPv4', address: '192.168.1.24', netmask: '255.255.255.0', cidr: '192.168.1.24/24', internal: false }],
};

describe('the certificate authority over plain HTTP', posixOnly, () => {
  let api;
  let dir;
  let stateFile;
  let peer;
  let gw;
  let httpPort;
  let ca;

  const homeNetwork = (on) => writeFileSync(stateFile, JSON.stringify({ homeNetwork: on }));

  before(async () => {
    api = await listen((req, res) => res.end('node'));
    dir = mkdtempSync(path.join(os.tmpdir(), 'tutti-tls-'));
    execFileSync('bash', ['-c', 'source "$0"; ensure_local_ca "$1"', caScript, dir]);
    ca = new X509Certificate(readFileSync(path.join(dir, 'ca.pem')));
    stateFile = path.join(dir, 'home-network.json');
    gw = startGateway(
      { ...configFromEnv({}), apiUrl: `http://127.0.0.1:${api.port}`, publicHostname: 'tutti.local', upstreamHost: `127.0.0.1:${api.port}`,
        httpsPort: 0, httpPort: 0, networkPort: 0, tlsDir: dir, caScript, networkCheckMs: 60_000, networkStateFile: stateFile },
      { readNetwork: () => ({ name: 'quinns-mac', address: '192.168.1.24' }), interfaces: () => INTERFACES, peerAddress: () => peer },
    );
    httpPort = await new Promise((r) => (gw.httpServer.listening ? r(gw.httpServer.address().port) : gw.httpServer.once('listening', () => r(gw.httpServer.address().port))));
  });

  after(async () => {
    gw.stop();
    await api.close();
  });

  beforeEach(() => {
    peer = '192.168.1.50';
    homeNetwork(true);
  });

  /** A plain-HTTP GET to the Mac's name; resolves the status, headers and body, or the error that closed it. */
  const get = (pathname, host = 'quinns-mac.local') =>
    new Promise((resolve) => {
      const req = http.request({ host: '127.0.0.1', port: httpPort, path: pathname, headers: { host } }, (res) => {
        const chunks = [];
        res.on('data', (c) => chunks.push(c));
        res.on('end', () => resolve({ status: res.statusCode, headers: res.headers, body: Buffer.concat(chunks) }));
      });
      req.on('error', (err) => resolve({ error: err.code ?? err.message }));
      req.end();
    });

  const fingerprint = (der) => createHash('sha256').update(der).digest('hex').toUpperCase().match(/../g).join(':');

  // L2-077 AC2
  test('a device on the home network downloads the authority in DER, with its fingerprint', async () => {
    const res = await get('/tutti-ca.crt');
    assert.equal(res.status, 200);
    assert.equal(res.headers['content-type'], 'application/x-x509-ca-cert');
    assert.match(res.headers['content-disposition'], /filename="tutti-ca\.crt"/);
    assert.deepEqual(res.body, ca.raw);
    assert.equal(fingerprint(res.body), ca.fingerprint256);
  });

  test('and in PEM', async () => {
    const res = await get('/tutti-ca.pem');
    assert.equal(res.status, 200);
    assert.equal(res.headers['content-type'], 'application/x-pem-file');
    assert.equal(new X509Certificate(res.body).fingerprint256, ca.fingerprint256);
  });

  test('by the Mac\u2019s address too, and this computer always', async () => {
    assert.equal((await get('/tutti-ca.crt', '192.168.1.24')).status, 200);
    homeNetwork(false);
    peer = '127.0.0.1';
    assert.equal((await get('/tutti-ca.crt', 'tutti.local')).status, 200);
  });

  test('a device is closed while home network access is off, and the internet always', async () => {
    homeNetwork(false);
    assert.ok((await get('/tutti-ca.crt')).error);
    homeNetwork(true);
    peer = '203.0.113.9';
    assert.ok((await get('/tutti-ca.crt')).error);
  });

  // L2-077 AC3
  test('every other plain-HTTP address redirects to HTTPS: the network name to port 7443, tutti.local to 443', async () => {
    const other = await get('/api/jobs?status=active');
    assert.equal(other.status, 308);
    assert.equal(other.headers.location, 'https://quinns-mac.local:7443/api/jobs?status=active');
    assert.equal((await get('/', '192.168.1.24')).headers.location, 'https://192.168.1.24:7443/');
    peer = '127.0.0.1';
    const local = await get('/settings/network', 'tutti.local');
    assert.equal(local.status, 308);
    assert.match(local.headers.location, /^https:\/\/tutti\.local(:\d+)?\/settings\/network$/);
  });

  test('no address serves the authority\u2019s private key', async () => {
    const key = readFileSync(path.join(dir, 'ca-key.pem'));
    for (const p of ['/ca-key.pem', '/tutti-ca-key.pem', '/tls/ca-key.pem', '/../ca-key.pem', '/%2e%2e/ca-key.pem', '/ca.pem', '/tutti-ca.crt/../ca-key.pem', '/tutti-ca.key']) {
      const res = await get(p);
      assert.notEqual(res.status, 200, p);
      assert.ok(!res.body?.includes(key.subarray(0, 40)), p);
      assert.ok(!String(res.body ?? '').includes('PRIVATE KEY'), p);
    }
  });

  test('only GET and HEAD fetch it', async () => {
    const res = await new Promise((resolve) => {
      const req = http.request({ host: '127.0.0.1', port: httpPort, path: '/tutti-ca.crt', method: 'POST', headers: { host: 'quinns-mac.local' } }, (r) => {
        r.resume();
        r.on('end', () => resolve(r.statusCode));
      });
      req.end();
    });
    assert.equal(res, 308);
  });
});
