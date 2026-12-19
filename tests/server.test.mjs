import { test } from 'node:test';
import assert from 'node:assert/strict';
import { createServer, repoRoot } from '../tools/issues-viewer/server.mjs';
import { request } from './helpers.mjs';

test('standalone server serves this repository without HSTS', async () => {
  const server = createServer(repoRoot);
  await new Promise((r) => server.listen(0, '127.0.0.1', r));
  try {
    const { port } = server.address();
    const res = await request(port, { path: '/api/issues' });
    assert.equal(res.status, 200);
    assert.equal(res.headers['strict-transport-security'], undefined);
    const body = JSON.parse(res.body);
    assert.ok(body.issues.some((i) => i.filename === '001-issues-viewer.md'));
    assert.ok(!body.issues.some((i) => i.filename === 'TEMPLATE.md'));
    const page = await request(port, { path: '/' });
    assert.match(page.body, /Tutti Issues/);
    const doc = await request(port, { path: '/api/doc?path=' + encodeURIComponent('../specs/L2.md') });
    assert.equal(doc.status, 200);
  } finally {
    await new Promise((r) => server.close(r));
  }
});
