// Traces to: L2-078 (web app origins: the gateway passes a client call's Origin through to the node, which decides),
// L2-058 (the app host's own-origin rule for everything else), L2-076 (a device's preflight carries no token)
import { test, describe, before, after, beforeEach } from 'node:test';
import assert from 'node:assert/strict';
import { createGateway } from '../scripts/lib/gateway.mjs';
import { listen, request } from './helpers.mjs';

const TOKEN = ['tutti', 'Ab3dExampleTokenValueForTestsOnly0000000000000'].join('_').slice(0, 49);
const WEB_APP = 'https://app.home.local:8443';

describe('a web app calls Tutti from another origin', () => {
  let api;
  let hits;
  let app;
  let net;
  let peer;

  before(async () => {
    hits = [];
    api = await listen((req, res) => {
      hits.push({ method: req.method, url: req.url, headers: req.headers });
      // The node decides: here it allows the web app, as it would for a token that lists it.
      res.writeHead(req.method === 'OPTIONS' ? 204 : 200, {
        'Access-Control-Allow-Origin': req.headers.origin ?? '',
        Vary: 'Origin',
        'Content-Type': 'application/json',
      });
      res.end(req.method === 'OPTIONS' ? undefined : '[]');
    });
    const base = { apiUrl: `http://127.0.0.1:${api.port}`, publicHostname: 'tutti.local', upstreamHost: `127.0.0.1:${api.port}`, httpsPort: 443 };
    const appGw = createGateway(base);
    app = await listen(appGw.handleRequest);
    const netGw = createGateway({ ...base, peerOf: () => peer, fromThisComputer: (p) => p === '127.0.0.1', admits: () => true });
    netGw.setNetwork({ name: 'quinns-mac', address: '192.168.1.24' });
    net = await listen(netGw.handleNetworkRequest);
  });

  after(async () => {
    await app.close();
    await net.close();
    await api.close();
  });

  beforeEach(() => {
    hits.length = 0;
    peer = '192.168.1.50';
  });

  const preflight = (port, host, path = '/api/jobs') =>
    request(port, {
      method: 'OPTIONS',
      path,
      headers: { host, origin: WEB_APP, 'access-control-request-method': 'GET', 'access-control-request-headers': 'authorization' },
    });

  // L2-078 AC1: the preflight and the call reach the node with the web app's own Origin.
  test('on tutti.local, a preflight and a call with a token keep their Origin, and the node answers them', async () => {
    const pre = await preflight(app.port, 'tutti.local');
    assert.equal(pre.status, 204);
    assert.equal(pre.headers['access-control-allow-origin'], WEB_APP);
    assert.equal(hits[0].method, 'OPTIONS');
    assert.equal(hits[0].headers.origin, WEB_APP);

    const call = await request(app.port, {
      path: '/api/jobs',
      headers: { host: 'tutti.local', origin: WEB_APP, authorization: `Bearer ${TOKEN}`, cookie: 'tutti-session=owner' },
    });
    assert.equal(call.status, 200);
    assert.equal(call.headers['access-control-allow-origin'], WEB_APP);
    assert.equal(hits[1].headers.origin, WEB_APP);
    // A web app never rides the owner's session, even where the browser would send it.
    assert.equal(hits[1].headers.cookie, undefined);
  });

  test('a stream asked for with access_token keeps its Origin too', async () => {
    const res = await request(app.port, { path: `/api/jobs/1/events?access_token=${TOKEN}`, headers: { host: 'tutti.local', origin: WEB_APP } });
    assert.equal(res.status, 200);
    assert.equal(hits[0].headers.origin, WEB_APP);
  });

  // L2-058, L2-047: without a token, another origin is still refused; the app's own origin is still rewritten.
  test('another origin without a token, or outside /api/, is still refused, and the app keeps its own-origin rule', async () => {
    assert.equal((await request(app.port, { method: 'POST', path: '/api/jobs', headers: { host: 'tutti.local', origin: WEB_APP } })).status, 403);
    assert.equal((await request(app.port, { path: '/', headers: { host: 'tutti.local', origin: WEB_APP, authorization: `Bearer ${TOKEN}` } })).status, 403);
    assert.equal(
      (await request(app.port, { method: 'OPTIONS', path: '/', headers: { host: 'tutti.local', origin: WEB_APP, 'access-control-request-method': 'GET' } })).status,
      403,
    );
    assert.equal(hits.length, 0);

    const own = await request(app.port, { method: 'POST', path: '/api/jobs', headers: { host: 'tutti.local', origin: 'https://tutti.local', cookie: 'tutti-session=owner' } });
    assert.equal(own.status, 200);
    assert.equal(hits[0].headers.origin, `http://127.0.0.1:${api.port}`);
    assert.equal(hits[0].headers.cookie, 'tutti-session=owner');
  });

  // L2-076: a browser on a phone sends its preflight without a token.
  test('on the network name, a device\u2019s preflight reaches the node without a token, marked as from the home network', async () => {
    const pre = await preflight(net.port, 'quinns-mac.local:7443');
    assert.equal(pre.status, 204);
    assert.equal(hits[0].headers.origin, WEB_APP);
    assert.equal(hits[0].headers['tutti-network'], 'home');

    const call = await request(net.port, { path: '/api/jobs', headers: { host: 'quinns-mac.local:7443', origin: WEB_APP, authorization: `Bearer ${TOKEN}` } });
    assert.equal(call.status, 200);
    assert.equal(hits[1].headers.origin, WEB_APP);

    // Still no call without a token (refused by the origin rule first), and no preflight outside /api/.
    assert.equal((await request(net.port, { path: '/api/jobs', headers: { host: 'quinns-mac.local:7443', origin: WEB_APP } })).status, 403);
    assert.equal((await request(net.port, { path: '/api/jobs', headers: { host: 'quinns-mac.local:7443' } })).status, 401);
    assert.equal((await preflight(net.port, 'quinns-mac.local:7443', '/')).status, 403);
    assert.equal(hits.length, 2);
  });
});
