import { ApplicationRef, inject } from '@angular/core';
import { ToastService } from '@tutti/components';
import { readDevice } from './this-device';

// L2-323. Fetch the deployment's hashed assets without navigating the full-screen document.
export function refreshUi(restore: () => Promise<ApplicationRef>): () => Promise<void> {
  const app = inject(ApplicationRef);
  const toasts = inject(ToastService);
  let busy = false;
  return async () => {
    if (busy) return;
    busy = true;
    let pending: HTMLLinkElement | undefined;
    try {
      const response = await fetch('/', { cache: 'no-store', redirect: 'error', signal: AbortSignal.timeout(15000) });
      if (!response.ok) throw new Error('UI unavailable');
      const shell = new DOMParser().parseFromString(await response.text(), 'text/html');
      if (readDevice(shell) !== readDevice(document)) throw new Error('Device changed');
      const entry = asset(shell, 'main', 'js');
      const css = asset(shell, 'styles', 'css');
      const previous = document.querySelector<HTMLLinkElement>('link[rel="stylesheet"][href*="styles"]');
      const module = await import(/* @vite-ignore */ entry);
      if (typeof module.mount !== 'function') throw new Error('Missing UI entry');
      if (css !== previous?.href) {
        pending = document.createElement('link');
        pending.rel = 'stylesheet';
        pending.href = css;
        pending.media = 'not all';
        await loadStyles(pending);
      }

      // Keep the original host and its CSP nonce. Only the Angular application is replaced.
      const host = document.querySelector('app-root')!;
      app.destroy();
      if (!host.isConnected) document.body.prepend(host);
      if (pending) pending.media = 'all';
      await module.mount();
      if (pending) previous?.remove();
    } catch (error) {
      pending?.remove();
      console.error('UI refresh failed', error);
      // A build that fails during bootstrap must not strand the owner on an empty screen.
      const notifications = app.destroyed ? (await restore()).injector.get(ToastService) : toasts;
      notifications.show({
        tone: 'warning',
        title: "Couldn't refresh Tutti",
        text: 'Try Refresh UI again when the node is available.',
      });
    } finally {
      busy = false;
    }
  };
}

function asset(shell: Document, name: 'main' | 'styles', extension: string): string {
  const attr = name === 'main' ? 'src' : 'href';
  const tag = name === 'main' ? 'script[type="module"]' : 'link[rel="stylesheet"]';
  const path = shell.querySelector(`${tag}[${attr}*="${name}"]`)?.getAttribute(attr);
  const url = new URL(path ?? '', document.baseURI);
  if (url.origin !== location.origin || !new RegExp(`^/${name}(-[A-Za-z0-9]+)?[.]${extension}$`).test(url.pathname)) {
    throw new Error('Unexpected UI asset');
  }
  return url.href;
}

function loadStyles(link: HTMLLinkElement): Promise<void> {
  return new Promise((resolve, reject) => {
    const timer = setTimeout(() => reject(new Error('Styles timed out')), 15000);
    link.onload = () => { clearTimeout(timer); resolve(); };
    link.onerror = () => { clearTimeout(timer); reject(new Error('Styles unavailable')); };
    document.head.append(link);
  });
}
