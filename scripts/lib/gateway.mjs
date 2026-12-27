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
// - App-host mode (L2-058), when TUTTI_PUBLIC_HOSTNAME (e.g. tutti.local) and
//   TUTTI_UPSTREAM_HOST (the node's 127.0.0.1:<port>) are set: only that Host
//   is answered (421 otherwise), a foreign Origin is refused (403), and Host and
//   Origin are rewritten to the node's own loopback authority so the node's
//   DNS-rebinding and CSRF checks (L2-047) hold unchanged. The node issues its
//   own __Host- cookies, so cookies pass through unchanged.
//
// - Network name (L2-075), when TUTTI_TLS_DIR is set: a third listener on
//   TUTTI_NETWORK_PORT (default 7443) answers https://<name>.local:7443 and
//   https://<address>:7443, the Mac's Bonjour name and home network address, with
//   the same Host and Origin handling as the app host. One certificate, kept in
//   TUTTI_TLS_DIR by network-cert.mjs, names tutti.local, <name>.local and the
//   address; both HTTPS listeners serve it and take a new one without a restart.
//
// - Home network access (L2-076): while the switch in TUTTI_NETWORK_STATE (the node's home-network.json) is on,
//   the network listener also accepts devices on the home network (home-network.mjs). From them it passes on
//   /api/ requests that carry a token, and what a tablet needs (L2-304), marked "Tutti-Network: home" with the device's address in
//   X-Forwarded-For, replacing whatever the request said; it drops cookies beside a token, both ways, and
//   answers 401 without one. A tablet needs the page and its files, POST /api/pairing, and any request with its
//   __Host-Tutti-Device cookie; of its cookies only Tutti's own are passed on, and the node checks them. Every other connection, and every connection while the switch is off, is closed
//   before the TLS handshake. tutti.local, on 443, still answers only this computer.
//
// - The certificate authority (L2-077): the HTTP listener serves Tutti's local CA, the one public file in
//   TUTTI_TLS_DIR, as /tutti-ca.crt (DER) and /tutti-ca.pem, so a device can fetch it before it trusts Tutti. It
//   accepts the same peers as the network listener; every other plain-HTTP request redirects, the network name and
//   address to port 7443. No other file is ever served, and never a key.
//
// - Web app origins (L2-078): an /api/ request from another origin that carries a client token, or is a browser's
//   CORS preflight for one, is passed to the node with its own Origin and without cookies; the node checks the
//   origin against the token's list and answers the CORS headers. Any other request from another origin is refused.
//
// Every listener binds TUTTI_GATEWAY_BIND (default 127.0.0.1). macOS lets a
// user bind port 443 only on the wildcard address, so with "::" or "0.0.0.0"
// every connection whose peer is not this computer is dropped before it is read:
// loopback, and on the network listener also the Mac's own network addresses and the home network.
// TLS material comes from TUTTI_TLS_DIR, or TUTTI_TLS_CERT and TUTTI_TLS_KEY (see docs/hosting-macos.md).

import http from 'node:http';
import https from 'node:https';
import { X509Certificate } from 'node:crypto';
import { readFileSync } from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { createIssuesViewerHandler } from './issues-viewer-handler.mjs';
import { NETWORK_CHECK_MS, NETWORK_PORT, createCertificateKeeper, readNetwork } from './network-cert.mjs';
import { acceptsPeer, normalizePeer, readHomeNetwork } from './home-network.mjs';

export const LOOPBACK = '127.0.0.1';
export const COOKIE_PREFIX = '__Host-Tutti';
/** Says which paired tablet a request is from (L2-304). The node sets it and checks it. */
const TABLET_COOKIE = '__Host-Tutti-Device';

/** Only Tutti's own cookies of a Cookie header. */
function tuttiCookies(header) {
  return String(header || '')
    .split(/;\s*/)
    .filter((cookie) => cookie.startsWith('__Host-Tutti'))
    .join('; ');
}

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

/** True when a socket's remote address is this computer (IPv4, IPv6 or IPv4-mapped loopback). */
export function isLoopbackPeer(address) {
  if (!address) return false;
  const a = String(address).replace(/^::ffff:/i, '');
  return a === '::1' || /^127\./.test(a);
}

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
 *   publicHostname?: string,
 *   upstreamHost?: string,
 *   peerOf?: (socket: import('node:net').Socket) => string | undefined,
 *   fromThisComputer?: (peer: string) => boolean,
 *   caFile?: string,
 *   admits?: (peer: string) => boolean,
 *   networkPort?: number,
 * }} options
 */
export function createGateway(options = {}) {
  const apiUrl = new URL(options.apiUrl || 'http://127.0.0.1:5000');
  const issuesHostname = (options.issuesHostname || '').trim().toLowerCase().replace(/\.$/, '');
  const issuesRoot = options.issuesRoot || '';
  const httpsPort = options.httpsPort ?? 443;
  const issuesHandler = issuesHostname && issuesRoot ? createIssuesViewerHandler(issuesRoot) : null;
  const publicHostname = (options.publicHostname || '').trim().toLowerCase().replace(/\.$/, '');
  const upstreamHost = (options.upstreamHost || '').trim();
  const appHost = Boolean(publicHostname && upstreamHost);
  const publicOrigin = `https://${publicHostname}${httpsPort === 443 ? '' : `:${httpsPort}`}`;
  const peerOf = options.peerOf ?? ((socket) => socket.remoteAddress);
  const fromThisComputer = options.fromThisComputer ?? isLoopbackPeer;
  const caFile = options.caFile || '';
  // Whether another device may still connect: checked again for each request, so a kept-alive connection from the
  // home network ends with the next request once the owner turns home network access off (L2-076).
  const admits = options.admits ?? (() => true);
  // The port devices use for the network name, which a redirect names; a test's port 0 stands for the usual one.
  const networkPort = options.networkPort || NETWORK_PORT;

  const isIssuesRequest = (req) => issuesHandler !== null && requestHostname(req) === issuesHostname;

  // L2-075: the Mac's network name and address, answered on the network listener.
  let network = { name: '', address: '' };

  /**
   * `origin` is the public origin the request came to, for an app-host or network request; null otherwise. `via`
   * says who sent it on the network listener: the device's address, and whether it is on the home network (L2-076);
   * and `webApp` when it is a web app's call from another origin (L2-078), whose Origin is kept.
   */
  function proxyToApi(req, res, origin = appHost ? publicOrigin : null, via = {}) {
    const headers = {};
    for (const [k, v] of Object.entries(req.headers)) {
      if (!HOP_BY_HOP.has(k.toLowerCase())) headers[k] = v;
    }
    if (origin) {
      headers.host = upstreamHost;
      if (headers.origin && !via.webApp) headers.origin = `http://${upstreamHost}`;
      if (headers.referer) headers.referer = String(headers.referer).replace(origin, `http://${upstreamHost}`);
    } else if (headers.cookie) {
      headers.cookie = fromHostCookies(headers.cookie);
    }
    headers['x-forwarded-proto'] = 'https';
    headers['x-forwarded-host'] = req.headers.host || '';
    headers['x-forwarded-for'] = via.peer || req.socket.remoteAddress || LOOPBACK;
    // L2-076 AC6: only the gateway says a request comes from the home network, and it never sends on a device's cookie.
    delete headers['tutti-network'];
    if ((via.home && !via.tablet) || via.webApp) delete headers.cookie;
    else if (via.tablet && headers.cookie) headers.cookie = tuttiCookies(headers.cookie);
    if (via.home) headers['tutti-network'] = 'home';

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
          const name = k.toLowerCase();
          if (name === 'set-cookie') {
            if (!via.home || via.tablet) out[k] = origin ? v : [].concat(v).map(toHostCookie);
          }
          else if (origin && name === 'location') out[k] = String(v).replace(`http://${upstreamHost}`, origin);
          else out[k] = v;
        }
        out['strict-transport-security'] = 'max-age=31536000';
        res.writeHead(up.statusCode || 502, out);
        up.pipe(res);
      },
    );
    upstream.on('error', (err) => {
      // While the node restarts (a redeploy), hold page loads and other reads for up to 60 s instead
      // of answering 502 at once. Only bodiless GET/HEAD are retried; they are safe to send again.
      const retries = req.gatewayRetries ?? 0;
      if (err.code === 'ECONNREFUSED' && (req.method === 'GET' || req.method === 'HEAD') && retries < 120 && !res.headersSent) {
        req.gatewayRetries = retries + 1;
        setTimeout(() => proxyToApi(req, res, origin, via), 500);
        return;
      }
      if (!res.headersSent) {
        res.writeHead(502, { 'Content-Type': 'text/plain; charset=utf-8', 'Cache-Control': 'no-store' });
        res.end('Bad Gateway');
      } else {
        res.destroy();
      }
    });
    if (req.readableEnded) upstream.end(); // a retry: the bodiless request was already read
    else req.pipe(upstream);
  }

  function refuse(res, status, text) {
    res.writeHead(status, { 'Content-Type': 'text/plain; charset=utf-8', 'Cache-Control': 'no-store' });
    res.end(text);
  }

  /** HTTPS listener handler. */
  function handleRequest(req, res) {
    if (isIssuesRequest(req)) {
      issuesHandler(req, res, { addHsts: true });
      return;
    }
    if (appHost) {
      if (requestHostname(req) !== publicHostname) return refuse(res, 421, 'Misdirected Request');
      const origin = req.headers.origin;
      if (origin && origin !== publicOrigin) {
        if (!isWebAppCall(req)) return refuse(res, 403, 'Forbidden');
        return proxyToApi(req, res, publicOrigin, { webApp: true });
      }
    }
    proxyToApi(req, res);
  }

  /**
   * Network listener handler (L2-075): only the Mac's network name and address (421 otherwise), and only an Origin
   * that is the address the request came to (403 otherwise), proxied as the app host is. From another device on
   * the home network, marked as such, what gets through is an /api/ request with a token (L2-076); and without one,
   * the page and its files, pairing, and a paired tablet's requests, with Tutti's own cookies (L2-304).
   */
  function handleNetworkRequest(req, res) {
    const hostname = requestHostname(req);
    const names = [network.name && `${network.name}.local`, network.address].filter(Boolean);
    if (!upstreamHost || !names.includes(hostname)) return refuse(res, 421, 'Misdirected Request');
    const origin = `https://${req.headers.host}`;
    const webApp = Boolean(req.headers.origin) && req.headers.origin !== origin;
    if (webApp && !isWebAppCall(req)) return refuse(res, 403, 'Forbidden');
    const peer = normalizePeer(peerOf(req.socket));
    const home = !fromThisComputer(peer);
    if (home && !admits(peer)) return req.socket.destroy();
    let tablet = false;
    if (home && !hasClientToken(req) && !isPreflight(req)) {
      const { pathname } = new URL(req.url || '/', 'https://device');
      const inApi = pathname.startsWith('/api/');
      const page = !inApi && (req.method === 'GET' || req.method === 'HEAD');
      tablet = page || (req.method === 'POST' && pathname === '/api/pairing') || tuttiCookies(req.headers.cookie).split('; ').some((cookie) => cookie.startsWith(`${TABLET_COOKIE}=`));
      if (!tablet && !inApi) return refuse(res, 403, 'Forbidden: another device can only read the Tutti page.');
      if (!tablet) {
        res.writeHead(401, { 'Content-Type': 'text/plain; charset=utf-8', 'Cache-Control': 'no-store', 'WWW-Authenticate': 'Bearer realm="tutti"' });
        res.end('Send a client token: Authorization: Bearer <token>.');
        return;
      }
    } else if (home && !new URL(req.url || '/', 'https://device').pathname.startsWith('/api/')) {
      return refuse(res, 403, 'Forbidden: a client token opens only the API.');
    }
    proxyToApi(req, res, origin, { peer, home, webApp, tablet });
  }

  /** A client token in the Authorization header, or in the address of a stream request (L2-060, L2-070). */
  function hasClientToken(req) {
    if (/^bearer\s+\S/i.test(String(req.headers.authorization || ''))) return true;
    return new URL(req.url || '/', 'https://client').searchParams.has('access_token');
  }

  /** A browser's CORS preflight: OPTIONS with Origin and Access-Control-Request-Method, which never carries a token. */
  function isPreflight(req) {
    return req.method === 'OPTIONS' && Boolean(req.headers.origin) && Boolean(req.headers['access-control-request-method']);
  }

  /** A web app's call from another origin (L2-078): under /api/, with a client token or as its preflight. */
  function isWebAppCall(req) {
    const pathname = new URL(req.url || '/', 'https://client').pathname;
    return pathname.startsWith('/api/') && (hasClientToken(req) || isPreflight(req));
  }

  /** The name and address the network listener answers. */
  function setNetwork(next) {
    network = { name: next.name || '', address: next.address || '' };
  }

  /** The local CA, DER for `.crt` and PEM for `.pem` (L2-077); 404 when there is none. */
  function serveAuthority(req, res, der) {
    let ca;
    try {
      ca = new X509Certificate(readFileSync(caFile));
    } catch {
      return refuse(res, 404, 'Not Found');
    }
    const body = der ? ca.raw : Buffer.from(ca.toString());
    res.writeHead(200, {
      'Content-Type': der ? 'application/x-x509-ca-cert' : 'application/x-pem-file',
      'Content-Disposition': `attachment; filename="${der ? 'tutti-ca.crt' : 'tutti-ca.pem'}"`,
      'Content-Length': body.length,
      'Cache-Control': 'no-store',
      'X-Content-Type-Options': 'nosniff',
    });
    res.end(req.method === 'HEAD' ? undefined : body);
  }

  /**
   * HTTP listener handler: the CA at exactly /tutti-ca.crt and /tutti-ca.pem (L2-077), and a 308 to HTTPS for
   * everything else, issues host included: the network name and address to port 7443, other names to 443.
   */
  function handleHttpRedirect(req, res) {
    const hostname = requestHostname(req);
    if (!hostname) {
      res.writeHead(400, { 'Content-Type': 'text/plain; charset=utf-8' });
      res.end('Bad Request');
      return;
    }
    const peer = normalizePeer(peerOf(req.socket));
    if (!fromThisComputer(peer) && !admits(peer)) return req.socket.destroy();
    const pathname = String(req.url || '/').split('?')[0];
    if (caFile && (req.method === 'GET' || req.method === 'HEAD') && (pathname === '/tutti-ca.crt' || pathname === '/tutti-ca.pem')) {
      return serveAuthority(req, res, pathname === '/tutti-ca.crt');
    }
    const networkNames = [network.name && `${network.name}.local`, network.address].filter(Boolean);
    const port = networkNames.includes(hostname) ? networkPort : httpsPort;
    const portSuffix = port === 443 ? '' : `:${port}`;
    const location = `https://${hostname}${portSuffix}${req.url || '/'}`;
    res.writeHead(308, { Location: location, 'Content-Length': 0, 'Cache-Control': 'no-store' });
    res.end();
  }

  return { issuesHostname, issuesRoot, requestHostname, handleRequest, handleHttpRedirect, handleNetworkRequest, setNetwork };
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
    publicHostname: env.TUTTI_PUBLIC_HOSTNAME || '',
    upstreamHost: env.TUTTI_UPSTREAM_HOST || '',
    bindAddress: env.TUTTI_GATEWAY_BIND || LOOPBACK,
    tlsDir: env.TUTTI_TLS_DIR || '',
    caScript: env.TUTTI_CA_SCRIPT || '',
    networkPort: Number(env.TUTTI_NETWORK_PORT || NETWORK_PORT),
    networkCheckMs: NETWORK_CHECK_MS,
    networkStateFile: env.TUTTI_NETWORK_STATE || '',
  };
}

/** This computer's own addresses: a connection from one of them comes from this Mac (L2-075). */
export function ownAddresses(interfaces = os.networkInterfaces()) {
  return new Set(Object.values(interfaces).flat().map((entry) => String(entry.address).toLowerCase()));
}

/**
 * Start the HTTPS and HTTP listeners on the bind address, accepting loopback peers only, and with TUTTI_TLS_DIR
 * the network listener, which also accepts the Mac's own addresses (L2-075) and, while the switch is on, the home
 * network (L2-076). `deps` lets tests stand in for the network name and address, the Mac's interfaces and
 * addresses, and the address a connection comes from.
 */
export function startGateway(config = configFromEnv(), deps = {}) {
  const interfaces = deps.interfaces ?? (() => os.networkInterfaces());
  const own = deps.ownAddresses ?? (() => ownAddresses(interfaces()));
  const peerOf = deps.peerAddress ?? ((socket) => socket.remoteAddress);
  const fromThisComputer = (peer) => isLoopbackPeer(peer) || own().has(normalizePeer(peer));
  const gateway = createGateway({
    ...config,
    peerOf,
    fromThisComputer,
    admits: (peer) => fromHomeNetwork(peer),
    caFile: config.tlsDir ? path.join(config.tlsDir, 'ca.pem') : '',
  });
  const servers = [];
  const keeper = config.tlsDir
    ? createCertificateKeeper({
        tlsDir: config.tlsDir,
        caScript: config.caScript,
        publicHostname: config.publicHostname || 'tutti.local',
        // L2-002 AC5: the issues host is answered on the HTTPS listener, which serves this certificate.
        extraHostnames: gateway.issuesHostname && gateway.issuesRoot ? [gateway.issuesHostname] : [],
        read: deps.readNetwork ?? readNetwork,
        onChange: (current) => {
          gateway.setNetwork(current);
          for (const server of servers) server.setSecureContext({ cert: current.cert, key: current.key });
        },
      })
    : null;
  keeper?.check();
  const tls = keeper?.current ?? (config.tlsCert && config.tlsKey ? { cert: readFileSync(config.tlsCert), key: readFileSync(config.tlsKey) } : null);
  if (!tls) throw new Error('TUTTI_TLS_DIR, or TUTTI_TLS_CERT and TUTTI_TLS_KEY, must name the certificate and key');
  const httpsServer = https.createServer({ cert: tls.cert, key: tls.key }, gateway.handleRequest);
  const httpServer = http.createServer(gateway.handleHttpRedirect);
  servers.push(httpsServer);
  const bind = config.bindAddress || LOOPBACK;
  // L2-076: this Mac, and the home network only while the owner has turned it on.
  const fromHomeNetwork = (peer) =>
    Boolean(keeper?.current) &&
    acceptsPeer(peer, { homeNetwork: readHomeNetwork(config.networkStateFile), interfaces: interfaces(), address: keeper.current.address });
  httpsServer.on('connection', (socket) => {
    if (!isLoopbackPeer(peerOf(socket))) socket.destroy();
  });
  // L2-077: devices fetch the CA over plain HTTP; everything else there only redirects.
  httpServer.on('connection', (socket) => {
    const peer = peerOf(socket);
    if (!fromThisComputer(peer) && !fromHomeNetwork(peer)) socket.destroy();
  });
  httpsServer.listen(config.httpsPort, bind);
  httpServer.listen(config.httpPort, bind);

  let networkServer = null;
  let timer = null;
  if (keeper?.current && Number.isInteger(config.networkPort)) {
    networkServer = https.createServer({ cert: tls.cert, key: tls.key }, gateway.handleNetworkRequest);
    servers.push(networkServer);
    networkServer.on('connection', (socket) => {
      const peer = peerOf(socket);
      // L2-076: the home network only while the owner has turned it on; closed before the TLS handshake otherwise.
      if (!fromThisComputer(peer) && !fromHomeNetwork(peer)) socket.destroy();
    });
    networkServer.listen(config.networkPort, bind);
    timer = setInterval(() => {
      try {
        keeper.check();
      } catch (err) {
        console.error(`gateway: could not issue the network certificate: ${err.message}`);
      }
    }, config.networkCheckMs ?? NETWORK_CHECK_MS);
    timer.unref();
  }

  const stop = () => {
    clearInterval(timer);
    for (const server of [httpsServer, httpServer, networkServer]) server?.close();
  };
  return { gateway, httpsServer, httpServer, networkServer, keeper, stop };
}

/** True when this module was invoked directly as the entry point (case-insensitive on Windows). */
export function isDirectRun(argv1, metaUrl, platform = process.platform) {
  if (!argv1 || !metaUrl) return false;
  const file = fileURLToPath(metaUrl, { windows: platform === 'win32' });
  if (platform === 'win32') {
    const norm = (p) => path.win32.resolve(String(p).replace(/^\/([A-Za-z]:)/, '$1')).toLowerCase();
    return norm(argv1) === norm(file);
  }
  return path.posix.resolve(argv1) === file;
}

if (isDirectRun(process.argv[1], import.meta.url)) {
  const config = configFromEnv();
  const { gateway, httpsServer, httpServer, networkServer, stop } = startGateway(config);
  httpsServer.on('listening', () =>
    console.log(
      `gateway: https://${config.publicHostname || LOOPBACK}:${config.httpsPort} (bind ${config.bindAddress}) -> ${config.apiUrl}` +
        (gateway.issuesHostname && gateway.issuesRoot
          ? `; ${gateway.issuesHostname} -> ${gateway.issuesRoot}`
          : '; issues virtual host disabled'),
    ),
  );
  httpServer.on('listening', () => console.log(`gateway: http://${config.bindAddress}:${config.httpPort} -> 308 https`));
  networkServer?.on('listening', () => console.log(`gateway: network name on port ${config.networkPort} -> ${config.apiUrl}`));
  for (const signal of ['SIGINT', 'SIGTERM']) {
    process.on(signal, () => {
      stop();
      httpServer.once('close', () => process.exit(0));
    });
  }
}
