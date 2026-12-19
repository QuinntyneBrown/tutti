#!/usr/bin/env node
// Loopback HTTPS and HTTP gateway for the permanent local Tutti host.
//
// - HTTPS (TUTTI_HTTPS_PORT, default 443) reverse-proxies to Tutti.Api at
//   TUTTI_API_URL (default http://127.0.0.1:5000). On those responses the
//   gateway rewrites upstream session cookies into the __Host-Tutti prefix so
//   they are Secure, host-only and Path=/.
// - HTTP (TUTTI_HTTP_PORT, default 80) answers every request with a
//   308 Permanent Redirect to the same URL over HTTPS.
// - When TUTTI_ISSUES_HOSTNAME (issues.<hostname>) and TUTTI_ISSUES_ROOT
//   (<host-root>/data/issues-site) are both set, requests whose Host header
//   matches issuesHostname are answered by the Issues Viewer handler with HSTS.
//   They never reach Tutti.Api and never receive __Host-Tutti cookies.
//
// Every listener binds 127.0.0.1 only. TLS material comes from TUTTI_TLS_CERT
// and TUTTI_TLS_KEY (see docs/hosting-macos.md).

import http from 'node:http';
import https from 'node:https';
import { readFileSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { createIssuesViewerHandler } from './issues-viewer-handler.mjs';

export const LOOPBACK = '127.0.0.1';
export const COOKIE_PREFIX = '__Host-Tutti';
const HOP_BY_HOP = new Set([
  'connection',
  'keep-alive',
  'proxy-authenticate',
  'proxy-authorization',
  'te',
  'trailer',
  'transfer-encoding',
  'upgrade',
]);

/** Lower-cased Host header without port, or '' when absent or malformed. */
export function requestHostname(req) {
  const host = String(req.headers.host || '').trim().toLowerCase();
  if (!host) return '';
  if (host.startsWith('[')) {
    const end = host.indexOf(']');
    return end === -1 ? '' : host.slice(0, end + 1);
  }
  return host.split(':')[0].replace(/\.$/, '');
}

/** Rewrite an upstream Set-Cookie into a __Host-Tutti cookie (Secure, Path=/, no Domain). */
export function toHostCookie(setCookie) {
  const parts = String(setCookie).split(';').map((p) => p.trim()).filter(Boolean);
  if (parts.length === 0) return setCookie;
  const [pair, ...attrs] = parts;
  const eq = pair.indexOf('=');
  if (eq <= 0) return setCookie;
  const name = pair.slice(0, eq);
  const value = pair.slice(eq + 1);
  const newName = name.startsWith(COOKIE_PREFIX) ? name : `${COOKIE_PREFIX}-${name}`;
  const kept = attrs.filter((a) => !/^(domain|path|secure)\b/i.test(a));
  return [`${newName}=${value}`, 'Path=/', 'Secure', ...kept].join('; ');
}

/** Strip the __Host-Tutti- prefix from incoming cookies before they go upstream. */
export function fromHostCookies(cookieHeader) {
  if (!cookieHeader) return cookieHeader;
  const prefix = `${COOKIE_PREFIX}-`;
  return String(cookieHeader)
    .split(';')
    .map((c) => c.trim())
    .filter(Boolean)
    .map((c) => (c.startsWith(prefix) ? c.slice(prefix.length) : c))
    .join('; ');
}

/**
 * Build the gateway request handlers.
 *
 * @param {{
 *   apiUrl?: string,
 *   issuesHostname?: string,
 *   issuesRoot?: string,
 *   httpsPort?: number,
 * }} options
 */
export function createGateway(options = {}) {
  const apiUrl = new URL(options.apiUrl || 'http://127.0.0.1:5000');
  const issuesHostname = (options.issuesHostname || '').trim().toLowerCase().replace(/\.$/, '');
  const issuesRoot = options.issuesRoot || '';
  const httpsPort = options.httpsPort ?? 443;
  const issuesHandler = issuesHostname && issuesRoot ? createIssuesViewerHandler(issuesRoot) : null;

  const isIssuesRequest = (req) => issuesHandler !== null && requestHostname(req) === issuesHostname;

  function proxyToApi(req, res) {
    const headers = {};
    for (const [k, v] of Object.entries(req.headers)) {
      if (!HOP_BY_HOP.has(k.toLowerCase())) headers[k] = v;
    }
    if (headers.cookie) headers.cookie = fromHostCookies(headers.cookie);
    headers['x-forwarded-proto'] = 'https';
    headers['x-forwarded-host'] = req.headers.host || '';
    headers['x-forwarded-for'] = req.socket.remoteAddress || LOOPBACK;

    const client = apiUrl.protocol === 'https:' ? https : http;
    const upstream = client.request(
      {
        protocol: apiUrl.protocol,
        hostname: apiUrl.hostname,
        port: apiUrl.port || (apiUrl.protocol === 'https:' ? 443 : 80),
        method: req.method,
        path: req.url,
        headers,
      },
      (up) => {
        const out = {};
        for (const [k, v] of Object.entries(up.headers)) {
          if (HOP_BY_HOP.has(k.toLowerCase())) continue;
          out[k] = k.toLowerCase() === 'set-cookie' ? [].concat(v).map(toHostCookie) : v;
        }
        out['strict-transport-security'] = 'max-age=31536000';
        res.writeHead(up.statusCode || 502, out);
        up.pipe(res);
      },
    );
    upstream.on('error', () => {
      if (!res.headersSent) {
        res.writeHead(502, { 'Content-Type': 'text/plain; charset=utf-8', 'Cache-Control': 'no-store' });
        res.end('Bad Gateway');
      } else {
        res.destroy();
      }
    });
    req.pipe(upstream);
  }

  /** HTTPS listener handler. */
  function handleRequest(req, res) {
    if (isIssuesRequest(req)) {
      issuesHandler(req, res, { addHsts: true });
      return;
    }
    proxyToApi(req, res);
  }

  /** HTTP listener handler: 308 to HTTPS for every host, issues host included. */
  function handleHttpRedirect(req, res) {
    const hostname = requestHostname(req);
    if (!hostname) {
      res.writeHead(400, { 'Content-Type': 'text/plain; charset=utf-8' });
      res.end('Bad Request');
      return;
    }
    const portSuffix = httpsPort === 443 ? '' : `:${httpsPort}`;
    const location = `https://${hostname}${portSuffix}${req.url || '/'}`;
    res.writeHead(308, { Location: location, 'Content-Length': 0, 'Cache-Control': 'no-store' });
    res.end();
  }

  return { issuesHostname, issuesRoot, requestHostname, handleRequest, handleHttpRedirect };
}

/** Read gateway configuration from the environment. */
export function configFromEnv(env = process.env) {
  return {
    apiUrl: env.TUTTI_API_URL || 'http://127.0.0.1:5000',
    issuesHostname: env.TUTTI_ISSUES_HOSTNAME || '',
    issuesRoot: env.TUTTI_ISSUES_ROOT || '',
    httpsPort: Number(env.TUTTI_HTTPS_PORT || 443),
    httpPort: Number(env.TUTTI_HTTP_PORT || 80),
    tlsCert: env.TUTTI_TLS_CERT || '',
    tlsKey: env.TUTTI_TLS_KEY || '',
  };
}

/** Start the HTTPS and HTTP listeners on 127.0.0.1. */
export function startGateway(config = configFromEnv()) {
  if (!config.tlsCert || !config.tlsKey) {
    throw new Error('TUTTI_TLS_CERT and TUTTI_TLS_KEY must name the loopback certificate and key');
  }
  const gateway = createGateway(config);
  const tls = { cert: readFileSync(config.tlsCert), key: readFileSync(config.tlsKey) };
  const httpsServer = https.createServer(tls, gateway.handleRequest);
  const httpServer = http.createServer(gateway.handleHttpRedirect);
  httpsServer.listen(config.httpsPort, LOOPBACK);
  httpServer.listen(config.httpPort, LOOPBACK);
  return { gateway, httpsServer, httpServer };
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const config = configFromEnv();
  const { gateway, httpsServer, httpServer } = startGateway(config);
  httpsServer.on('listening', () =>
    console.log(
      `gateway: https://${LOOPBACK}:${config.httpsPort} -> ${config.apiUrl}` +
        (gateway.issuesHostname && gateway.issuesRoot
          ? `; ${gateway.issuesHostname} -> ${gateway.issuesRoot}`
          : '; issues virtual host disabled'),
    ),
  );
  httpServer.on('listening', () => console.log(`gateway: http://${LOOPBACK}:${config.httpPort} -> 308 https`));
  for (const signal of ['SIGINT', 'SIGTERM']) {
    process.on(signal, () => {
      httpsServer.close();
      httpServer.close(() => process.exit(0));
    });
  }
}
