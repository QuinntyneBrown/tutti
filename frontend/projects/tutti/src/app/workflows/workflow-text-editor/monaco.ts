import type { editor, languages } from 'monaco-editor-core';

export interface MonacoApi {
  readonly editor: typeof editor;
  readonly languages: typeof languages;
}

let loadingApi: Promise<MonacoApi> | undefined;

function registerTuttiLanguages(api: MonacoApi): void {
  const registered = new Set(api.languages.getLanguages().map((lang) => lang.id));
  if (!registered.has('tutti-prompt')) {
    api.languages.register({ id: 'tutti-prompt' });
    api.languages.setMonarchTokensProvider('tutti-prompt', {
      tokenizer: {
        root: [
          [/\{\{[A-Za-z_][A-Za-z0-9_.-]*\}\}/, 'keyword'],
          [/\{\{[^}]*\}\}/, 'invalid'],
          [/^#+ .*$/, 'type'],
          [/`[^`]*`/, 'string'],
        ],
      },
    });
  }
  if (!registered.has('tutti-json')) {
    api.languages.register({ id: 'tutti-json' });
    api.languages.setMonarchTokensProvider('tutti-json', {
      tokenizer: {
        root: [
          [/\s+/, 'white'],
          [/"(?:\\.|[^"\\])*"(?=\s*:)/, 'attribute.name'],
          [/"(?:\\.|[^"\\])*"/, 'string'],
          [/-?\d+(?:\.\d+)?(?:[eE][+-]?\d+)?/, 'number'],
          [/\b(?:true|false|null)\b/, 'keyword'],
          [/[{}[\],:]/, 'delimiter'],
        ],
      },
    });
  }
}

/** Load the same-origin editor assets (editor + languages) once, on demand. */
export function loadMonacoApi(): Promise<MonacoApi> {
  if (loadingApi) return loadingApi;
  const base = new URL('monaco/', document.baseURI);
  const link = document.createElement('link');
  link.rel = 'stylesheet';
  link.href = new URL('editor.css', base).href;
  const styles = new Promise<void>((resolve, reject) => {
    link.onload = () => resolve();
    link.onerror = reject;
  });
  document.head.append(link);
  globalThis.MonacoEnvironment = {
    getWorker: () => new Worker(new URL('worker.js', base), { type: 'module' }),
  };
  const url = new URL('editor.js', base).href;
  loadingApi = Promise.all([import(/* @vite-ignore */ url), styles])
    .then(([module]) => {
      const api: MonacoApi = { editor: module.editor, languages: module.languages };
      registerTuttiLanguages(api);
      return api;
    })
    .catch((error) => {
      loadingApi = undefined;
      link.remove();
      throw error;
    });
  return loadingApi;
}

/** Load the same-origin editor assets only on the first expanded input. */
export function loadMonaco(): Promise<typeof editor> {
  return loadMonacoApi().then((api) => api.editor);
}
