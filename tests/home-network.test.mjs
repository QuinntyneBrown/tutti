// Traces to: L2-304 (AC3, AC6 to AC8: what a tablet reaches), L2-076 (AC1-AC6: the gateway's home network access on port 7443), L2-042 AC1 (the node listens only on loopback), L2-058 (tutti.local answers only this computer)
import { test, describe, before, after, beforeEach } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { mkdtempSync, writeFileSync } from 'node:fs';
import https from 'node:https';
import os from 'node:os';
import path from 'node:path';
import tls from 'node:tls';
import { fileURLToPath } from 'node:url';
import { startGateway, configFromEnv } from '../scripts/lib/gateway.mjs';
import { acceptsPeer } from '../scripts/lib/home-network.mjs';
import { listen } from './helpers.mjs';

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const caScript = path.join(repoRoot, 'installer/macos/local-ca.sh');
const posixOnly = { skip: process.platform === 'win32' && 'needs /bin/bash and openssl' };
const TOKEN = ['tutti', 'Qm8xV2kR5nL0pZ3aW7yD1sH6jF9tB4cE9xY4b7e9c21'].join('_');

/** The Mac's interfaces: Wi-Fi on 192.168.1.0/24, and a VPN. */
const INTERFACES = {
  lo0: [{ family: 'IPv4', address: '127.0.0.1', netmask: '255.0.0.0', cidr: '127.0.0.1/8', internal: true }],
  en0: [
    { family: 'IPv4', address: '192.168.1.24', netmask: '255.255.255.0', cidr: '192.168.1.24/24', internal: false },
    { family: 'IPv6', address: 'fe80::1c2b:3a4d:5e6f:7a8b', netmask: 'ffff:ffff:ffff:ffff::', cidr: 'fe80::1c2b:3a4d:5e6f:7a8b/64', internal: false, scopeid: 14 },
    { family: 'IPv6', address: 'fd12:3456:789a:1::24', netmask: 'ffff:ffff:ffff:ffff::', cidr: 'fd12:3456:789a:1::24/64', internal: false, scopeid: 0 },
  ],
  utun3: [{ family: 'IPv4', address: '100.64.0.2', netmask: '255.255.255.255', cidr: '100.64.0.2/32', internal: false }],
};

describe('which devices may connect to port 7443', () => {
  const at = (peer, homeNetwork) => acceptsPeer(peer, { homeNetwork, interfaces: INTERFACES, address: '192.168.1.24' });

  test('this computer always', () => {
    for (const peer of ['127.0.0.1', '::1', '::ffff:127.0.0.1', '192.168.1.24', '100.64.0.2']) {
      assert.equal(at(peer, false), true, peer);
      assert.equal(at(peer, true), true, peer);
    }
  });

  // L2-076 AC2
  test('nothing else while home network access is off', () => {
    for (const peer of ['192.168.1.50', '::ffff:192.168.1.50', 'fe80::aa:bb%en0']) assert.equal(at(peer, false), false, peer);
  });

  test('the Wi-Fi or Ethernet subnet, and IPv6 on the link, while it is on', () => {
    for (const peer of ['192.168.1.50', '::ffff:192.168.1.50', '192.168.1.254', 'fe80::aa:bb%en0', 'fe80::aa:bb', 'fd12:3456:789a:1::9']) assert.equal(at(peer, true), true, peer);
  });

  // L2-076 AC4
  test('never the internet or another network, even while it is on', () => {
    for (const peer of ['203.0.113.9', '8.8.8.8', '10.0.0.9', '192.168.2.50', '172.16.0.4', '100.64.0.9', '2001:db8::1', 'fd12:3456:789a:2::9', 'fe80::aa:bb%utun3', '']) {
      assert.equal(at(peer, true), false, peer);
    }
  });

  test('no home network address, no home network', () => {
    assert.equal(acceptsPeer('192.168.1.50', { homeNetwork: true, interfaces: INTERFACES, address: null }), false);
  });
});

describe('home network access through the gateway', posixOnly, () => {
  let api;
  let hits;
  let dir;
  let stateFile;
  let peer;
  let gw;
  let port;
  let httpsPort;

  const homeNetwork = (on) => writeFileSync(stateFile, JSON.stringify({ homeNetwork: on }));

  before(async () => {
    hits = [];
    api = await listen((req, res) => {
      hits.push({ url: req.url, headers: req.headers });
      res.writeHead(200, { 'Content-Type': 'application/json', 'Set-Cookie': 'tutti-session=abc; Path=/; HttpOnly' });
      res.end('{"name":"Kitchen tablet"}');
    });
    dir = mkdtempSync(path.join(os.tmpdir(), 'tutti-tls-'));
    execFileSync('bash', ['-c', 'source "$0"; ensure_local_ca "$1"', caScript, dir]);
    stateFile = path.join(dir, 'home-network.json');
    gw = startGateway(
      { ...configFromEnv({}), apiUrl: `http://127.0.0.1:${api.port}`, publicHostname: 'tutti.local', upstreamHost: `127.0.0.1:${api.port}`,
        httpsPort: 0, httpPort: 0, networkPort: 0, tlsDir: dir, caScript, networkCheckMs: 60_000, networkStateFile: stateFile },
      { readNetwork: () => ({ name: 'quinns-mac', address: '192.168.1.24' }), interfaces: () => INTERFACES, peerAddress: () => peer },
    );
    const portOf = (s) => new Promise((r) => (s.listening ? r(s.address().port) : s.once('listening', () => r(s.address().port))));
    port = await portOf(gw.networkServer);
    httpsPort = await portOf(gw.httpsServer);
  });

  after(async () => {
    gw.stop();
    await api.close();
  });

  beforeEach(() => {
    hits.length = 0;
    peer = '192.168.1.50';
  });

  /** A TLS handshake from the device; resolves 'handshake' or the error that ended it first. */
  const handshake = (p = port, servername = 'quinns-mac.local') =>
    new Promise((resolve) => {
      const socket = tls.connect({ host: '127.0.0.1', port: p, servername, rejectUnauthorized: false }, () => {
        socket.end();
        resolve('handshake');
      });
      socket.on('error', (err) => resolve(err.code ?? err.message));
      socket.on('close', () => resolve('closed'));
    });

  /** An HTTPS request from the device to the network name. */
  const call = (pathname, headers = {}, method = 'GET') =>
    new Promise((resolve, reject) => {
      const req = https.request(
        { host: '127.0.0.1', port, servername: 'quinns-mac.local', method, path: pathname, rejectUnauthorized: false, headers: { host: `quinns-mac.local:${port}`, ...headers } },
        (res) => {
          const chunks = [];
          res.on('data', (c) => chunks.push(c));
          res.on('end', () => resolve({ status: res.statusCode, headers: res.headers, body: Buffer.concat(chunks).toString() }));
        },
      );
      req.on('error', reject);
      req.end();
    });

  // L2-076 AC2: off until the owner turns it on.
  test('a device is closed before the TLS handshake while home network access is off', async () => {
    assert.notEqual(await handshake(), 'handshake');
    homeNetwork(false);
    assert.notEqual(await handshake(), 'handshake');
  });

  // L2-076 AC1
  test('with it on, a device on the Wi-Fi reaches the client routes with its token, marked as the home network', async () => {
    homeNetwork(true);
    const res = await call('/api/client', { authorization: `Bearer ${TOKEN}` });
    assert.equal(res.status, 200);
    assert.equal(hits.length, 1);
    assert.equal(hits[0].headers['tutti-network'], 'home');
    assert.equal(hits[0].headers['x-forwarded-for'], '192.168.1.50');
    assert.equal(hits[0].headers.authorization, `Bearer ${TOKEN}`);
    assert.equal(res.headers['set-cookie'], undefined, 'no cookie reaches another device');
  });

  test('a stream with the token in its address gets through', async () => {
    homeNetwork(true);
    const res = await call(`/api/jobs/aaaaaaaa-0000-0000-0000-000000000001/events?access_token=${TOKEN}`, { accept: 'text/event-stream' });
    assert.equal(res.status, 200);
    assert.equal(hits[0].headers['tutti-network'], 'home');
  });

  // L2-076 AC3
  test('without a token a device gets 401 under /api/, and it does not reach the node', async () => {
    homeNetwork(true);
    const noToken = await call('/api/jobs');
    assert.equal(noToken.status, 401);
    assert.equal(noToken.headers['www-authenticate'], 'Bearer realm="tutti"');
    const session = await call('/api/jobs', { cookie: '__Host-Tutti=owner; __Host-Tutti-CSRF=owner' });
    assert.equal(session.status, 401);
    for (const res of [noToken, session]) assert.equal(res.headers['set-cookie'], undefined);
    assert.equal(hits.length, 0);
  });

  // L2-304 AC6: the node decides what the page is; the gateway passes on the page, its files and the code.
  test('without a token a device reaches the page and pairing, marked as the home network', async () => {
    homeNetwork(true);
    assert.equal((await call('/')).status, 200);
    assert.equal((await call('/main.js', {}, 'HEAD')).status, 200);
    assert.equal((await call('/api/pairing', {}, 'POST')).status, 200);
    assert.deepEqual(hits.map((h) => h.headers['tutti-network']), ['home', 'home', 'home']);
    assert.equal((await call('/', {}, 'POST')).status, 403);
    assert.equal((await call('/api/pairing')).status, 401);
    assert.equal((await call('/api/pairing/x', {}, 'POST')).status, 401);
    assert.equal(hits.length, 3);
  });

  // L2-304 AC3, AC8
  test('a tablet cookie takes a request to the node with Tutti\u2019s cookies only, and cookies come back', async () => {
    homeNetwork(true);
    const res = await call('/api/jobs', { cookie: 'other=1; __Host-Tutti-Device=d; __Host-Tutti=s; __Host-Tutti-CSRF=c' });
    assert.equal(res.status, 200);
    assert.equal(hits[0].headers.cookie, '__Host-Tutti-Device=d; __Host-Tutti=s; __Host-Tutti-CSRF=c');
    assert.equal(hits[0].headers['tutti-network'], 'home');
    assert.deepEqual(res.headers['set-cookie'], ['tutti-session=abc; Path=/; HttpOnly']);
    const foreign = await call('/api/jobs', { cookie: '__Host-Tutti-Device=d', origin: 'https://evil.example' }, 'POST');
    assert.equal(foreign.status, 403);
    assert.equal(hits.length, 1);
  });

  // L2-304 AC7
  test('a tablet cookie opens nothing while home network access is off', async () => {
    homeNetwork(false);
    await assert.rejects(call('/api/jobs', { cookie: '__Host-Tutti-Device=d' }));
    assert.equal(hits.length, 0);
  });

  test('a cookie a device sends beside a token does not reach the node', async () => {
    homeNetwork(true);
    await call('/api/client', { authorization: `Bearer ${TOKEN}`, cookie: '__Host-Tutti-Device=d; __Host-Tutti=stolen' });
    assert.equal(hits[0].headers.cookie, undefined);
  });

  // L2-076 AC4
  test('the internet and other networks are closed before the TLS handshake, even with it on', async () => {
    homeNetwork(true);
    for (const outside of ['203.0.113.9', '10.0.0.9', '192.168.2.50']) {
      peer = outside;
      assert.notEqual(await handshake(), 'handshake', outside);
    }
    assert.equal(hits.length, 0);
  });

  // L2-076 AC5: tutti.local's listener answers only this computer.
  test('port 443 closes a device on the Wi-Fi', async () => {
    homeNetwork(true);
    assert.notEqual(await handshake(httpsPort, 'tutti.local'), 'handshake');
  });

  // L2-076 AC6
  test('a device that claims to be this computer is still marked as the home network', async () => {
    homeNetwork(true);
    await call('/api/client', { authorization: `Bearer ${TOKEN}`, 'tutti-network': 'local', 'x-forwarded-for': '127.0.0.1' });
    assert.equal(hits[0].headers['tutti-network'], 'home');
    assert.equal(hits[0].headers['x-forwarded-for'], '192.168.1.50');
  });

  test('this computer is not marked, and any mark it sends is dropped', async () => {
    homeNetwork(true);
    peer = '127.0.0.1';
    await call('/api/client', { authorization: `Bearer ${TOKEN}`, 'tutti-network': 'home' });
    assert.equal(hits[0].headers['tutti-network'], undefined);
  });

  test('a connection kept open ends with its next request once the switch is off', async () => {
    homeNetwork(true);
    const agent = new https.Agent({ keepAlive: true, maxSockets: 1 });
    const send = () =>
      new Promise((resolve) => {
        const req = https.request(
          { host: '127.0.0.1', port, servername: 'quinns-mac.local', path: '/api/client', agent, rejectUnauthorized: false,
            headers: { host: `quinns-mac.local:${port}`, authorization: `Bearer ${TOKEN}` } },
          (res) => {
            res.resume();
            res.on('end', () => resolve(res.statusCode));
          },
        );
        req.on('error', (err) => resolve(err.code ?? err.message));
        req.end();
      });
    assert.equal(await send(), 200);
    homeNetwork(false);
    assert.notEqual(await send(), 200);
    assert.equal(hits.length, 1);
    agent.destroy();
  });

  test('the switch is followed for the next connection', async () => {
    homeNetwork(true);
    assert.equal(await handshake(), 'handshake');
    homeNetwork(false);
    assert.notEqual(await handshake(), 'handshake');
  });
});

test('the gateway reads the switch from the node\u2019s data folder', () => {
  assert.equal(configFromEnv({ TUTTI_NETWORK_STATE: '/x/home-network.json' }).networkStateFile, '/x/home-network.json');
  const plist = execFileSync('bash', ['-c', 'source "$0"; render_gateway_plist "$@"', path.join(repoRoot, 'installer/macos/launchd.sh'),
    '/Users/me/Library/Application Support/Tutti', '/Users/me/Library/Logs/Tutti', 'tutti.local', '7700', '/opt/homebrew/bin/node'], { encoding: 'utf8' });
  assert.match(plist, /<key>TUTTI_NETWORK_STATE<\/key>\s*<string>\/Users\/me\/Library\/Application Support\/Tutti\/home-network\.json<\/string>/);
});
