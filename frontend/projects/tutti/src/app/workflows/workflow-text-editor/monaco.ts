import type { editor } from 'monaco-editor-core';

let loading: Promise<typeof editor> | undefined;

/** Load the same-origin editor assets only on the first expanded input. */
export function loadMonaco(): Promise<typeof editor> {
  if (loading) return loading;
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
  loading = Promise.all([import(/* @vite-ignore */ url), styles])
    .then(([module]) => module.editor)
    .catch((error) => {
      loading = undefined;
      link.remove();
      throw error;
    });
  return loading;
}
