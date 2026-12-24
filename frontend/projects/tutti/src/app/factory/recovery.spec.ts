// Traces to: L2-108, L2-109, L2-111 and L2-262 AC4
import { vi } from 'vitest';
afterEach(() => vi.unstubAllGlobals());
import { renderApp } from '../testing/render-app';
it('keeps Computers free of the Troubleshoot link on /jobs', async () => {
  const app = await renderApp('/jobs');
  await app.node();
  expect(app.el.querySelector('app-computers-panel a[href="/diagnostics"]')).toBeNull();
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
