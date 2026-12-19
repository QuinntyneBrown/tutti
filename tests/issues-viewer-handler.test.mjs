import { test, describe, before, after } from 'node:test';
import assert from 'node:assert/strict';
import { symlink, writeFile } from 'node:fs/promises';
import path from 'node:path';
import { createIssuesViewerHandler, parseIssueMeta, listIssues, readDeployedAt } from '../scripts/lib/issues-viewer-handler.mjs';
import { makeSite, listen, request } from './helpers.mjs';

const EPIC = `# 003 — Epic: Payments

**Status:** Completed · **Type:** Epic · **Journey:** J01 · **Effort:** 2 days

- [x] one
- [X] two
- [ ] three

\`\`\`md
- [ ] not counted inside a fence
\`\`\`
`;

describe('parseIssueMeta', () => {
  // L2-001 AC2, AC3
  test('reads status, epic flag, journey, effort and checklist counts', () => {
    const meta = parseIssueMeta('003-payments.md', EPIC);
    assert.equal(meta.number, '003');
    assert.equal(meta.title, 'Epic: Payments');
    assert.equal(meta.status, 'completed');
    assert.equal(meta.isTracking, true);
    assert.equal(meta.isReadme, false);
    assert.equal(meta.journey, 'J01');
    assert.equal(meta.effortDays, 2);
    assert.equal(meta.checkedCount, 2);
    assert.equal(meta.uncheckedCount, 1);
    assert.equal(meta.totalChecks, 3);
    assert.match(meta.metaLine, /^\*\*Status:\*\* Completed/);
    assert.equal(meta.content, EPIC);
  });

  // L2-001 AC1
  test('README is an overview and open is the default status', () => {
    assert.equal(parseIssueMeta('README.md', '# Issues').status, 'overview');
    const open = parseIssueMeta('010-x.md', '# 010 — X\n\n**Status:** Open · **Journey:** n/a · **Effort:** 0.5 days\n');
    assert.equal(open.status, 'open');
    assert.equal(open.isTracking, false);
    assert.equal(open.journey, null);
    assert.equal(open.effortDays, 0.5);
  });
});

describe('createIssuesViewerHandler', () => {
  let site;
  let srv;

  before(async () => {
    site = await makeSite({
      'tools/issues-viewer/index.html': '<!DOCTYPE html><title>viewer</title>',
      'docs/issues/README.md': '# Issues',
      'docs/issues/TEMPLATE.md': '# NNN — Title\n\n**Status:** Open',
      'docs/issues/002-b.md': '# 002 — B\n\n**Status:** Open',
      'docs/issues/001-a.md': '# 001 — A\n\n**Status:** Done\n\n- [x] t',
      'docs/specs/L2.md': '# L2',
      'docs/specs/notes.txt': 'not markdown',
      'docs/design-system/tokens/tokens.css': ':root{}',
      'docs/design-system/assets/logo.svg': '<svg/>',
      'secret.md': 'outside docs',
      'secret.css': 'outside design system',
      '.deployed-at': '2026-12-19T10:00:00Z\n',
    });
    // Windows needs Developer Mode or admin rights to create symlinks; without
    // one, link.md is simply missing and is still rejected below.
    await symlink(path.join(site, 'secret.md'), path.join(site, 'docs/specs/link.md')).catch((err) => {
      if (err.code !== 'EPERM') throw err;
    });
    const handler = createIssuesViewerHandler(site);
    srv = await listen((req, res) => handler(req, res, { addHsts: false }));
  });
  after(() => srv.close());

  const get = (p, opts = {}) => request(srv.port, { path: p, ...opts });

  // L2-001 AC1
  test('/api/issues lists issues in order, excludes TEMPLATE.md and returns deployedAt', async () => {
    const res = await get('/api/issues');
    assert.equal(res.status, 200);
    const body = JSON.parse(res.body);
    assert.equal(body.issuesDir, 'docs/issues');
    assert.equal(body.deployedAt, '2026-12-19T10:00:00Z');
    assert.deepEqual(body.issues.map((i) => i.filename), ['README.md', '001-a.md', '002-b.md']);
    assert.equal(body.issues[1].status, 'completed');
    assert.equal(body.issues[0].status, 'overview');
  });

  test('serves the viewer at / and /index.html', async () => {
    for (const p of ['/', '/index.html']) {
      const res = await get(p);
      assert.equal(res.status, 200);
      assert.match(res.headers['content-type'], /^text\/html/);
      assert.match(res.body, /viewer/);
    }
  });

  // L2-001 AC6
  test('every response is private, no-store and has no HSTS when addHsts is false', async () => {
    for (const p of ['/', '/api/issues', '/nope', '/__tutti_host/health']) {
      const res = await get(p);
      assert.equal(res.headers['cache-control'], 'private, no-store', p);
      assert.equal(res.headers['strict-transport-security'], undefined, p);
    }
  });

  // L2-001 AC5
  test('rejects methods other than GET and HEAD', async () => {
    const res = await get('/api/issues', { method: 'POST' });
    assert.equal(res.status, 405);
    assert.equal(res.headers.allow, 'GET, HEAD');
  });

  test('HEAD returns headers without a body', async () => {
    const res = await get('/api/issues', { method: 'HEAD' });
    assert.equal(res.status, 200);
    assert.equal(res.body, '');
  });

  test('health endpoint', async () => {
    const res = await get('/__tutti_host/health');
    assert.equal(res.status, 200);
    assert.equal(JSON.parse(res.body).status, 'ok');
  });

  // L2-001 AC4
  test('/api/doc serves Markdown inside docs/ by issue-relative or root-relative path', async () => {
    for (const p of ['../specs/L2.md', 'docs/specs/L2.md']) {
      const res = await get('/api/doc?path=' + encodeURIComponent(p));
      assert.equal(res.status, 200, p);
      assert.deepEqual(JSON.parse(res.body), { path: 'docs/specs/L2.md', content: '# L2' });
    }
  });

  // L2-001 AC4
  test('/api/doc rejects traversal, non-Markdown, absolute paths and escaping symlinks', async () => {
    const bad = ['../../secret.md', 'docs/../secret.md', '/etc/passwd.md', '../specs/notes.txt', '', '../specs/link.md', '../specs/missing.md'];
    for (const p of bad) {
      const res = await get('/api/doc?path=' + encodeURIComponent(p));
      assert.equal(res.status, 400, p);
      assert.doesNotMatch(res.body, /outside docs/);
    }
  });

  // L2-001 AC7
  test('design-system route serves CSS only, inside docs/design-system/', async () => {
    assert.equal((await get('/docs/design-system/tokens/tokens.css')).status, 200);
    assert.match((await get('/docs/design-system/tokens/tokens.css')).headers['content-type'], /^text\/css/);
    assert.equal((await get('/docs/design-system/assets/logo.svg')).status, 404);
    assert.equal((await get('/docs/design-system/../../secret.css')).status, 404);
    assert.equal((await get('/docs/design-system/%2e%2e/%2e%2e/secret.css')).status, 404);
  });

  test('unknown paths are 404', async () => {
    assert.equal((await get('/docs/issues/001-a.md')).status, 404);
    assert.equal((await get('/secret.md')).status, 404);
  });

  test('HSTS is added when requested', async () => {
    const handler = createIssuesViewerHandler(site);
    const s = await listen((req, res) => handler(req, res, { addHsts: true }));
    try {
      const res = await request(s.port, { path: '/api/issues' });
      assert.match(res.headers['strict-transport-security'], /max-age=\d+/);
    } finally {
      await s.close();
    }
  });

  test('listIssues and readDeployedAt tolerate a missing folder and stamp', async () => {
    const empty = await makeSite({ 'x.txt': '' });
    assert.deepEqual(await listIssues(empty), []);
    assert.equal(await readDeployedAt(empty), null);
    await writeFile(path.join(empty, '.deployed-at'), '\n');
    assert.equal(await readDeployedAt(empty), null);
  });
});
