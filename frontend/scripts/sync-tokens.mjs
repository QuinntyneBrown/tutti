// Copies the design-system tokens (docs/design-system/tokens/tokens.css) into the
// component library as SCSS, so the app, the library, the mocks and the design
// system all use the same custom properties. Run `npm run sync:tokens` after the
// design system changes; never edit the generated file by hand.
import { readFileSync, writeFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const source = resolve(here, '../../docs/design-system/tokens/tokens.css');
const target = resolve(here, '../projects/components/src/styles/_tokens.scss');

const header = `// GENERATED from docs/design-system/tokens/tokens.css by frontend/scripts/sync-tokens.mjs.
// Do not edit by hand: change the design system, then run \`npm run sync:tokens\`.

`;
const next = header + readFileSync(source, 'utf8');
const check = process.argv.includes('--check');
let current = '';
try {
  current = readFileSync(target, 'utf8');
} catch {
  /* first run */
}
if (check) {
  // Compare without line endings: a Windows checkout turns LF into CRLF in both files.
  const lf = (text) => text.replace(/\r\n/g, '\n');
  if (lf(current) !== lf(next)) {
    console.error(
      '_tokens.scss is out of date with docs/design-system/tokens/tokens.css. Run `npm run sync:tokens`.',
    );
    process.exit(1);
  }
  console.log('_tokens.scss matches the design-system tokens.');
} else {
  writeFileSync(target, next);
  console.log(`Wrote ${target}`);
}
