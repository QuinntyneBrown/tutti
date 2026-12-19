// Traces to: L2-057
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readdir, readFile } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');

async function sourceFiles(dir) {
  const out = [];
  for (const entry of await readdir(dir, { withFileTypes: true })) {
    if (['bin', 'obj', 'node_modules', 'Support'].includes(entry.name)) continue;
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) out.push(...(await sourceFiles(full)));
    else if (/\.cs$/.test(entry.name) && !/^(GlobalUsings|AssemblyInfo)/.test(entry.name)) out.push(full);
  }
  return out;
}

// L2-057 AC3: every acceptance test file names the requirements it covers in its header.
test('every acceptance test file starts with a "Traces to: L2-xxx" header', async () => {
  const files = await sourceFiles(path.join(repoRoot, 'backend', 'tests', 'Tutti.Acceptance'));
  assert.ok(files.length > 0);
  const missing = [];
  for (const file of files) {
    const head = (await readFile(file, 'utf8')).split('\n').slice(0, 3).join('\n');
    if (!/^\/\/ Traces to: L2-\d{3}/m.test(head)) missing.push(path.relative(repoRoot, file));
  }
  assert.deepEqual(missing, [], `files without a Traces to header: ${missing.join(', ')}`);
});
