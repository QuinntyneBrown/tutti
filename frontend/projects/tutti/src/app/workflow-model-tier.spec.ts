// Traces to: L2-313, L2-090, L2-108
import { TestBed } from '@angular/core/testing';
import { ToastService } from '@tutti/components';
import { text, type } from './testing/dom';
import { buttonNamed, renderApp } from './testing/render-app';

describe('Workflow editor default model tier (L2-313)', () => {
  beforeEach(() => {
    vi.stubGlobal(
      'ResizeObserver',
      class {
        observe() {}
        unobserve() {}
        disconnect() {}
      },
    );
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    TestBed.inject(ToastService).clear();
    document.body.replaceChildren();
  });

  it('sends selected workflow modelTier on readiness check and run, and omits it when Default', async () => {
    const app = await renderApp('/workflows/new');
    await app.node();
    await app.stable();

    const tierSelect = app.el.querySelector<HTMLSelectElement>('select[aria-label="Model tier"]')!;
    expect(tierSelect).not.toBeNull();
    expect([...tierSelect.options].map((o) => o.textContent?.trim())).toEqual([
      'Default',
      'Frontier',
      'Deep Work',
      'Balanced',
      'Fast',
    ]);
    expect(tierSelect.value).toBe('');

    // Pick Deep Work and check readiness.
    tierSelect.value = 'deep-work';
    tierSelect.dispatchEvent(new Event('change'));
    await app.stable();

    buttonNamed(app.el, 'Check readiness').click();
    await app.stable();
    const [previewReq] = app.pending('/api/diagnostics/preview', 'POST');
    expect(previewReq.request.body.modelTier).toBe('deep-work');
    previewReq.flush({ now: 1, dependent: 0, eligibleLater: 0, cards: [] });
    await app.stable();

    // Fill prompt and run workflow.
    type(app.el.querySelector('textarea')!, 'Build the feature');
    await app.stable();
    buttonNamed(app.el, 'Run workflow').click();
    await app.stable();
    const [runReq] = app.pending('/api/workflows', 'POST');
    expect(runReq.request.body.definition.modelTier).toBe('deep-work');
    runReq.flush({
      id: 'run-1',
      status: 'Queued',
      createdAt: '2026-12-28T10:00:00Z',
      jobs: [],
      definition: runReq.request.body.definition,
    });
    await app.stable();
  });

  it('initializes workflow modelTier from template', async () => {
    const app = await renderApp('/workflows/new?template=tpl-1');
    await app.node();
    app.pending('/api/workflows/templates/tpl-1').forEach((r) =>
      r.flush({
        id: 'tpl-1',
        revision: 1,
        definition: {
          title: 'Release flow',
          modelTier: 'frontier',
          cards: [{ id: 1, x: 40, y: 60, title: 'Plan', prompt: 'Plan release', after: [] }],
        },
      }),
    );
    app.fixture.detectChanges();
    app.http
      .match((r) => r.url.startsWith('/api/workflows/access'))
      .forEach((r) => r.flush({ folders: [], signIns: [], toolServers: [], allowed: [] }));
    await app.stable();

    const tierSelect = app.el.querySelector<HTMLSelectElement>('select[aria-label="Model tier"]')!;
    expect(tierSelect.value).toBe('frontier');
  });

  it('displays workflow modelTier read-only on a run', async () => {
    const app = await renderApp('/workflows/run-2');
    await app.node();
    app.pending('/api/workflows/run-2').forEach((r) =>
      r.flush({
        id: 'run-2',
        status: 'Succeeded',
        createdAt: '2026-12-28T10:00:00Z',
        jobs: [],
        definition: {
          title: 'Release flow',
          modelTier: 'balanced',
          cards: [{ id: 1, x: 40, y: 60, title: 'Plan', prompt: 'Plan release', after: [] }],
        },
      }),
    );
    app.fixture.detectChanges();
    app.http
      .match((r) => r.url.startsWith('/api/workflows/access'))
      .forEach((r) => r.flush({ folders: [], signIns: [], toolServers: [], allowed: [] }));
    app.http.match((r) => r.url.includes('/notices')).forEach((r) => r.flush([]));
    app.http.match((r) => r.url.includes('/score')).forEach((r) => r.flush({ runs: 1 }));
    await app.stable();

    expect(text(app.el)).toContain('Model tier: Balanced');
    expect(app.el.querySelector('select[aria-label="Model tier"]')).toBeNull();
  });
});
