import { test } from 'node:test';
import assert from 'node:assert/strict';
import http from 'node:http';
import { writeFile } from 'node:fs/promises';
import path from 'node:path';
import { createIssuesViewerHandler } from '../scripts/lib/issues-viewer-handler.mjs';
import { makeSite, listen } from './helpers.mjs';

/** Open /api/events and resolve with the response once headers arrive. */
function openStream(port) {
  return new Promise((resolve, reject) => {
    const req = http.get({ host: '127.0.0.1', port, path: '/api/events' }, (res) => resolve({ req, res }));
    req.on('error', reject);
  });
}

function nextEvent(res, name, timeoutMs = 5000) {
  return new Promise((resolve, reject) => {
    let buf = '';
    const timer = setTimeout(() => { res.off('data', onData); reject(new Error(`no "${name}" event`)); }, timeoutMs);
    function onData(chunk) {
      buf += chunk.toString('utf8');
      if (new RegExp(`^event: ${name}$`, 'm').test(buf)) {
        clearTimeout(timer);
        res.off('data', onData);
        resolve(buf);
      }
    }
    res.on('data', onData);
  });
}

test('the viewer pushes a change event when an issue file changes', async () => {
  const site = await makeSite({
    'tools/issues-viewer/index.html': '<!DOCTYPE html>',
    'docs/issues/001-a.md': '# 001 — A\n\n**Status:** Open',
  });
  const handler = createIssuesViewerHandler(site);
  const srv = await listen((req, res) => handler(req, res));
  try {
    const { req, res } = await openStream(srv.port);
    assert.equal(res.statusCode, 200);
    assert.match(res.headers['content-type'], /^text\/event-stream/);
    await nextEvent(res, 'ready');

    const changed = nextEvent(res, 'change');
    await writeFile(path.join(site, 'docs/issues/001-a.md'), '# 001 — A\n\n**Status:** Completed');
    await changed;
    req.destroy();
  } finally {
    srv.server.closeAllConnections?.();
    await srv.close();
    handler.close?.();
  }
});
