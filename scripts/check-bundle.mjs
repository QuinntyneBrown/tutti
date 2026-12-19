// L2-052 AC1: the initial bundle (every script and stylesheet index.html loads at start)
// must be no more than 300 KB compressed. Run after `ng build`; exits 1 above the budget.
import { readFile } from 'node:fs/promises';
import path from 'node:path';
import { gzipSync } from 'node:zlib';
import { fileURLToPath } from 'node:url';

export const BUDGET_BYTES = 300 * 1024;

export async function initialBundleSize(outDir) {
  const html = await readFile(path.join(outDir, 'index.html'), 'utf8');
  const files = [...html.matchAll(/<(?:script[^>]*\bsrc|link[^>]*rel="(?:stylesheet|modulepreload)"[^>]*\bhref)="([^"]+)"/g)]
    .map((m) => m[1])
    .filter((f) => !/^(https?:)?\/\//.test(f));
  let total = 0;
  const sizes = [];
  for (const file of new Set(files)) {
    const bytes = gzipSync(await readFile(path.join(outDir, file.split('?')[0])), { level: 9 }).length;
    sizes.push([file, bytes]);
    total += bytes;
  }
  return { total, sizes };
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  const outDir = process.argv[2] ?? path.join(path.dirname(fileURLToPath(import.meta.url)), '..', 'backend', 'src', 'Tutti.Node', 'wwwroot');
  const { total, sizes } = await initialBundleSize(outDir);
  for (const [file, bytes] of sizes) console.log(`${(bytes / 1024).toFixed(1).padStart(8)} KB  ${file}`);
  console.log(`${(total / 1024).toFixed(1).padStart(8)} KB  initial, compressed (budget ${BUDGET_BYTES / 1024} KB)`);
  if (total > BUDGET_BYTES) {
    console.error('Initial bundle is over budget (L2-052).');
    process.exit(1);
  }
}
