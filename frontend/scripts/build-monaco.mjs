// Bundle the plain-text editor separately so the shell loads neither its JS nor its CSS.
// Monaco creates theme styles at runtime. Give just those styles Tutti's existing CSP
// nonce at build time, without patching the DOM or changing the installed dependency.
import { build } from 'esbuild';
import { readFile, copyFile } from 'node:fs/promises';

const layoutHelpers = String.raw`
function layoutMarkup(html) {
  return html.replace(/(<(?:div|span) [^>]*?)style="/g, '$1data-layout="');
}
function applyLayout(line) {
  for (const node of [line,...line.querySelectorAll('[data-layout]')]) {
    for (const pair of (node.dataset.layout || '').split(';')) {
      const [name,value] = pair.split(':');
      if (/^(top|bottom|left|right|width|height|line-height|padding-right)$/.test(name) && /^-?[\d.]+px$/.test(value))
        node.style.setProperty(name,value);
      if (name==='unicode-bidi' && value==='isolate') node.style.unicodeBidi='isolate';
    }
    node.removeAttribute('data-layout');
  }
}
`;

const outdir = 'node_modules/.cache/tutti-monaco';
const options = { bundle: true, format: 'esm', minify: true, outdir, legalComments: 'linked' };
await build({
  ...options,
  entryPoints: { editor: 'monaco-editor-core/esm/vs/editor/editor.api.js' },
  loader: { '.ttf': 'file' },
  plugins: [
    {
      name: 'monaco-csp',
      setup(builder) {
        // The view renderer emits HTML with pixel offsets for lines and selections.
        // Under style-src-attr 'none' those lines would all overlap. Keep Monaco's
        // escaping and Trusted Types policy, then set layout through the DOM API.
        builder.onLoad({ filter: /[\\/]editor[\\/]browser[\\/]view[\\/]viewLayer\.js$/ }, async ({ path }) => {
          const source = await readFile(path, 'utf8');
          if (
            source.match(/sb\.build\(\)/g)?.length !== 2 ||
            source.match(/line\.setDomNode\(/g)?.length !== 2
          )
            throw new Error('Review Monaco line layout support');
          return {
            contents:
              layoutHelpers +
              source
                .replaceAll('sb.build()', 'layoutMarkup(sb.build())')
                .replace(/line\.setDomNode\((\w+)\);/g, 'applyLayout($1); $&'),
          };
        });

        builder.onLoad({ filter: /domStylesheets\.js$/ }, async ({ path }) => {
          const source = await readFile(path, 'utf8');
          const declaration = "const style = document.createElement('style');";
          if (!source.includes(declaration)) throw new Error('Review Monaco style nonce support');
          return {
            contents: source.replace(
              declaration,
              declaration +
                "style.nonce = document.querySelector('app-root')?.getAttribute('ngCspNonce') ?? '';",
            ),
          };
        });
      },
    },
  ],
});
await build({
  ...options,
  stdin: {
    contents:
      "import {start} from 'monaco-editor-core/esm/vs/editor/editor.worker.start.js'; start(() => ({}));",
    resolveDir: process.cwd(),
  },
  entryNames: 'worker',
});
await copyFile('node_modules/monaco-editor-core/LICENSE', outdir + '/LICENSE.txt');
await copyFile(
  'node_modules/monaco-editor-core/ThirdPartyNotices.txt',
  outdir + '/ThirdPartyNotices.txt',
);
