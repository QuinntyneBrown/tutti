/**
 * Registers the service worker (L2-266), only in a secure context. Without it the app works as before, so an
 * unsupported or refused registration says nothing. The browser's HTTP cache never answers for the worker.
 */
export async function registerServiceWorker(view: Window): Promise<void> {
  if (!view.isSecureContext || !view.navigator.serviceWorker) return;
  try {
    await view.navigator.serviceWorker.register('/sw.js', { scope: '/', updateViaCache: 'none' });
  } catch {
    // The offline page is all that is lost.
  }
}
