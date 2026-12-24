// Traces to: L2-266 AC2: through the gateway the installable app's files keep the node's content types and cache headers.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { createGateway } from '../scripts/lib/gateway.mjs';
import { listen, request } from './helpers.mjs';

test('the gateway passes the manifest, icons and worker on with their headers unchanged', async () => {
  const served = {
    '/manifest.webmanifest': { 'content-type': 'application/manifest+json', 'cache-control': 'no-cache' },
    '/sw.js': { 'content-type': 'text/javascript', 'cache-control': 'no-cache' },
    '/icons/icon-192.png': { 'content-type': 'image/png' },
  };
  const node = await listen((req, res) => res.writeHead(200, served[req.url]).end('file'));
  const gateway = await listen(createGateway({ apiUrl: `http://127.0.0.1:${node.port}`, httpsPort: 443 }).handleRequest);
  try {
    for (const [path, headers] of Object.entries(served)) {
      const response = await request(gateway.port, { path, headers: { host: 'tutti.local' } });
      assert.equal(response.status, 200, path);
      for (const [name, value] of Object.entries(headers)) assert.equal(response.headers[name], value, `${path} ${name}`);
      if (!headers['cache-control']) assert.equal(response.headers['cache-control'], undefined, path);
    }
  } finally {
    await gateway.close();
    await node.close();
  }
});
