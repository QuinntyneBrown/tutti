// Traces to: L2-108, L2-109 and L2-111
import { vi } from 'vitest';
afterEach(() => vi.unstubAllGlobals());
import { renderApp } from '../testing/render-app';
it('opens owner checks from Computers', async () => {
  const app = await renderApp('/jobs');
  await app.node();
  expect(app.el.querySelector('a[href="/diagnostics"]')).toBeTruthy();
});
it('offers the required agent and read-only check on workflow drafts', async () => {
  vi.stubGlobal(
    'ResizeObserver',
    class {
      observe() {}
      disconnect() {}
      unobserve() {}
    },
  );
  const app = await renderApp('/workflows/new');
  expect(app.el.textContent).toContain('Check readiness');
  expect(app.el.querySelector('select[aria-label="Required agent"]')).toBeTruthy();
});
