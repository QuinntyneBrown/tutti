import { test, describe, before, after } from 'node:test';
import assert from 'node:assert/strict';
import { createGateway, requestHostname, toHostCookie, fromHostCookies, configFromEnv, isDirectRun } from '../scripts/lib/gateway.mjs';
import { makeSite, listen, request } from './helpers.mjs';

describe('gateway issues virtual host', () => {
  let api;
  let apiHits;
  let gatewayHttps;
  let gatewayHttp;

  before(async () => {
    apiHits = [];
    api = await listen((req, res) => {
      apiHits.push({ url: req.url, cookie: req.headers.cookie, host: req.headers.host });
      res.writeHead(200, { 'Set-Cookie': 'session=abc; Path=/api; HttpOnly; SameSite=Lax', 'Content-Type': 'text/plain' });
      res.end('api');
    });
    const site = await makeSite({
      'tools/issues-viewer/index.html': '<!DOCTYPE html><title>issues</title>',
      'docs/issues/001-a.md': '# 001 — A\n\n**Status:** Open',
    });
    const gw = createGateway({
      apiUrl: `http://127.0.0.1:${api.port}`,
      issuesHostname: 'issues.tutti.qb',
      issuesRoot: site,
      httpsPort: 443,
    });
    // The HTTPS handler does not depend on TLS, so plain HTTP servers exercise it.
    gatewayHttps = await listen(gw.handleRequest);
    gatewayHttp = await listen(gw.handleHttpRedirect);
  });
  after(async () => {
    await gatewayHttps.close();
    await gatewayHttp.close();
    await api.close();
  });

  // L2-002 AC1
  test('plain HTTP is upgraded with 308 to the same URL over HTTPS', async () => {
    const res = await request(gatewayHttp.port, { path: '/x?y=1', headers: { host: 'issues.tutti.qb' } });
    assert.equal(res.status, 308);
    assert.equal(res.headers.location, 'https://issues.tutti.qb/x?y=1');
  });

  // L2-002 AC2
  test('the issues host is served by the viewer handler with HSTS and never reaches the API', async () => {
    apiHits.length = 0;
    for (const host of ['issues.tutti.qb', 'ISSUES.tutti.qb:443', 'issues.tutti.qb.']) {
      const res = await request(gatewayHttps.port, { path: '/api/issues', headers: { host } });
      assert.equal(res.status, 200, host);
      assert.equal(JSON.parse(res.body).issues[0].filename, '001-a.md');
      assert.match(res.headers['strict-transport-security'], /max-age/);
      assert.equal(res.headers['set-cookie'], undefined);
      assert.equal(res.headers['cache-control'], 'private, no-store');
    }
    const page = await request(gatewayHttps.port, { path: '/', headers: { host: 'issues.tutti.qb', cookie: '__Host-Tutti-session=abc' } });
    assert.match(page.body, /issues/);
    assert.equal(page.headers['set-cookie'], undefined);
    assert.equal(apiHits.length, 0);
  });

  // L2-002 AC3
  test('other hosts are proxied to Tutti.Api with __Host-Tutti cookies', async () => {
    apiHits.length = 0;
    const res = await request(gatewayHttps.port, { path: '/api/me', headers: { host: 'tutti.qb', cookie: '__Host-Tutti-session=abc; theme=dark' } });
    assert.equal(res.status, 200);
    assert.equal(res.body, 'api');
    assert.equal(apiHits.length, 1);
    assert.equal(apiHits[0].url, '/api/me');
    assert.equal(apiHits[0].cookie, 'session=abc; theme=dark');
    assert.deepEqual(res.headers['set-cookie'], ['__Host-Tutti-session=abc; Path=/; Secure; HttpOnly; SameSite=Lax']);
  });

  test('a request for the issues API path on the app host still goes to the API', async () => {
    apiHits.length = 0;
    await request(gatewayHttps.port, { path: '/api/issues', headers: { host: 'tutti.qb' } });
    assert.equal(apiHits.length, 1);
  });

  test('upstream failure is a 502', async () => {
    const gw = createGateway({ apiUrl: 'http://127.0.0.1:1' });
    const s = await listen(gw.handleRequest);
    try {
      const res = await request(s.port, { headers: { host: 'tutti.qb' } });
      assert.equal(res.status, 502);
    } finally {
      await s.close();
    }
  });
});

describe('gateway helpers', () => {
  test('requestHostname strips the port, case and trailing dot', () => {
    assert.equal(requestHostname({ headers: { host: 'Issues.Tutti.QB:8443' } }), 'issues.tutti.qb');
    assert.equal(requestHostname({ headers: { host: '[::1]:443' } }), '[::1]');
    assert.equal(requestHostname({ headers: {} }), '');
  });

  test('cookie rewriting round-trips', () => {
    assert.equal(toHostCookie('a=1; Domain=x; Path=/p; Secure'), '__Host-Tutti-a=1; Path=/; Secure');
    assert.equal(fromHostCookies('__Host-Tutti-a=1; b=2'), 'a=1; b=2');
  });

  test('the issues host is disabled unless hostname and root are both set', () => {
    const gw = createGateway({ issuesHostname: 'issues.tutti.qb' });
    assert.equal(gw.issuesRoot, '');
    const cfg = configFromEnv({ TUTTI_ISSUES_HOSTNAME: 'issues.tutti.qb', TUTTI_ISSUES_ROOT: '/x' });
    assert.equal(cfg.issuesHostname, 'issues.tutti.qb');
    assert.equal(cfg.httpsPort, 443);
    assert.equal(cfg.httpPort, 80);
  });

  // L2-058 AC8: Windows drive-letter casing differences must still launch gateway.mjs when invoked directly.
  test('isDirectRun matches Windows paths regardless of drive-letter case and stays exact on POSIX', () => {
    assert.equal(isDirectRun('c:\\Users\\ada\\AppData\\Local\\Programs\\Tutti\\gateway\\gateway.mjs',
      'file:///C:/Users/ada/AppData/Local/Programs/Tutti/gateway/gateway.mjs', 'win32'), true);
    assert.equal(isDirectRun('C:\\other\\gateway.mjs',
      'file:///C:/Users/ada/gateway/gateway.mjs', 'win32'), false);
    assert.equal(isDirectRun(String.raw`\\server\share\My App\gateway.mjs`,
      'file://server/share/My%20App/gateway.mjs', 'win32'), true);
    assert.equal(isDirectRun('/opt/tutti/gateway.mjs', 'file:///opt/tutti/gateway.mjs', 'linux'), true);
    assert.equal(isDirectRun('/opt/Tutti/gateway.mjs', 'file:///opt/tutti/gateway.mjs', 'linux'), false);
    assert.equal(isDirectRun('', 'file:///opt/tutti/gateway.mjs', 'linux'), false);
  });
});

// Traces to: L2-058 AC2, AC8
describe('gateway app-host mode for tutti.local', () => {
  let node;
  let hits;
  let httpsServer;
  let httpServer;

  before(async () => {
    hits = [];
    node = await listen((req, res) => {
      hits.push({ url: req.url, host: req.headers.host, origin: req.headers.origin, cookie: req.headers.cookie });
      res.writeHead(200, { 'Set-Cookie': '__Host-tutti-session=ok; Path=/; Secure; HttpOnly', 'Content-Type': 'application/json' });
      res.end('{"status":"healthy"}');
    });
    const gw = createGateway({
      apiUrl: `http://127.0.0.1:${node.port}`,
      publicHostname: 'tutti.local',
      upstreamHost: `127.0.0.1:${node.port}`,
      httpsPort: 443,
    });
    httpsServer = await listen(gw.handleRequest);
    httpServer = await listen(gw.handleHttpRedirect);
  });
  after(async () => {
    await httpsServer.close();
    await httpServer.close();
    await node.close();
  });

  test('rewrites Host and Origin for tutti.local, keeps __Host- cookies and adds HSTS', async () => {
    hits.length = 0;
    const res = await request(httpsServer.port, {
      path: '/api/health',
      headers: { host: 'tutti.local', origin: 'https://tutti.local', cookie: '__Host-tutti-session=ok' },
    });
    assert.equal(res.status, 200);
    assert.equal(hits.length, 1);
    assert.equal(hits[0].host, `127.0.0.1:${node.port}`);
    assert.equal(hits[0].origin, `http://127.0.0.1:${node.port}`);
    assert.equal(hits[0].cookie, '__Host-tutti-session=ok');
    assert.deepEqual(res.headers['set-cookie'], ['__Host-tutti-session=ok; Path=/; Secure; HttpOnly']);
    assert.match(res.headers['strict-transport-security'], /max-age/);
  });

  test('refuses unknown Host with 421 and foreign Origin with 403 before reaching the node', async () => {
    hits.length = 0;
    const badHost = await request(httpsServer.port, { path: '/api/health', headers: { host: 'evil.example' } });
    assert.equal(badHost.status, 421);
    const badOrigin = await request(httpsServer.port, {
      method: 'POST',
      path: '/api/jobs',
      headers: { host: 'tutti.local', origin: 'https://evil.example' },
    });
    assert.equal(badOrigin.status, 403);
    assert.equal(hits.length, 0);
  });

  test('redirects plain HTTP for tutti.local with 308 to HTTPS', async () => {
    const res = await request(httpServer.port, { path: '/jobs?q=1', headers: { host: 'tutti.local' } });
    assert.equal(res.status, 308);
    assert.equal(res.headers.location, 'https://tutti.local/jobs?q=1');
  });
});
