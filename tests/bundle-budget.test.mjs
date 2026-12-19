// Traces to: L2-052
// AC1: the production build fails when the initial bundle is over 300 KB compressed.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { mkdtemp, readFile, writeFile } from 'node:fs/promises';
import { randomBytes } from 'node:crypto';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { BUDGET_BYTES, initialBundleSize } from '../scripts/check-bundle.mjs';

test('the web build runs the compressed bundle check', async () => {
  const pkg = JSON.parse(await readFile(new URL('../src/Tutti.Web/package.json', import.meta.url), 'utf8'));
  assert.match(pkg.scripts.build, /ng build && node \.\.\/\.\.\/scripts\/check-bundle\.mjs/);
  assert.equal(BUDGET_BYTES, 300 * 1024);
});

test('initial size counts the gzipped files index.html loads', async () => {
  const dir = await mkdtemp(path.join(tmpdir(), 'tutti-bundle-'));
  await writeFile(path.join(dir, 'index.html'), '<link rel="stylesheet" href="s.css"><script src="main.js" type="module"></script><script src="https://cdn.example/x.js"></script>');
  await writeFile(path.join(dir, 's.css'), 'a'.repeat(10_000));
  await writeFile(path.join(dir, 'main.js'), randomBytes(400 * 1024));
  const { total, sizes } = await initialBundleSize(dir);
  assert.deepEqual(sizes.map(([f]) => f), ['s.css', 'main.js']);
  assert.ok(total > BUDGET_BYTES, 'random bytes do not compress, so 400 KB is over budget');
});
