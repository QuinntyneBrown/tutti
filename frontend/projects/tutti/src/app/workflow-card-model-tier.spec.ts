// Traces to: L2-313, L2-090
import { TestBed } from '@angular/core/testing';
import { ToastService } from '@tutti/components';
import { field, text, type } from './testing/dom';
import { buttonNamed, renderApp } from './testing/render-app';

describe('Workflow card model tier override (L2-313)', () => {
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

  it('overrides modelTier on a job card, renders a canvas tag, resets to Inherit, and hides on pause cards', async () => {
    const app = await renderApp('/workflows/new');
    await app.node();
    await app.stable();

    // Workflow tier is Default -> card Inherit option reads "Inherit (Default)".
    const details = app.el.querySelector<HTMLElement>('.workflow__details')!;
    const cardTierField = field(details, 'Model tier');
    expect(cardTierField).toBeTruthy();
    const cardSelect = cardTierField.querySelector<HTMLSelectElement>('select')!;
    expect([...cardSelect.options].map((o) => o.textContent?.trim())).toEqual([
      'Inherit (Default)',
      'Frontier',
      'Deep Work',
      'Balanced',
      'Fast',
    ]);
    expect(app.el.querySelector('.workflow-card__tier')).toBeNull();

    // Choosing workflow tier updates the Inherit label.
    const wfTier = app.el.querySelector<HTMLSelectElement>('select[aria-label="Model tier"]')!;
    wfTier.value = 'deep-work';
    wfTier.dispatchEvent(new Event('change'));
    await app.stable();
    expect(cardSelect.options[0].textContent?.trim()).toBe('Inherit (Deep Work)');

    // Overriding the card sets a canvas badge and sends card.modelTier on Run.
    cardSelect.value = 'fast';
    cardSelect.dispatchEvent(new Event('change'));
    await app.stable();
    expect(text(app.el.querySelector('.workflow-card__tier'))).toBe('Fast');

    // Adding a Pause hides the card-level Model tier control.
    buttonNamed(app.el, 'Add pause').click();
    await app.stable();
    expect(field(app.el.querySelector<HTMLElement>('.workflow__details')!, 'Model tier')).toBeUndefined();

    // Switch back to Job 1, submit run, verify card.modelTier = 'fast'.
    app.el.querySelectorAll<HTMLButtonElement>('.workflow-card__face')[0].click();
    app.fixture.detectChanges();
    app.http
      .match((r) => r.url.startsWith('/api/workflows/access'))
      .forEach((r) => r.flush({ folders: [], signIns: [], toolServers: [], allowed: [] }));
    await app.stable();
    type(app.el.querySelector('textarea')!, 'Run fast check');
    app.el.querySelectorAll<HTMLButtonElement>('.workflow-card__face')[1].click();
    await app.stable();
    type(app.el.querySelector('textarea')!, 'Review before continuing');
    await app.stable();

    buttonNamed(app.el, 'Run workflow').click();
    await app.stable();
    const [req] = app.pending('/api/workflows', 'POST');
    expect(req.request.body.definition.modelTier).toBe('deep-work');
    expect(req.request.body.definition.cards[0].modelTier).toBe('fast');
    expect('modelTier' in req.request.body.definition.cards[1]).toBe(false);
    req.flush({
      id: 'run-card-tier',
      status: 'Queued',
      createdAt: '2026-12-28T10:00:00Z',
      jobs: [],
      definition: req.request.body.definition,
    });
  });

  it('clears card.modelTier and badge when reset back to Inherit', async () => {
    const app = await renderApp('/workflows/new');
    await app.node();
    await app.stable();

    const details = app.el.querySelector<HTMLElement>('.workflow__details')!;
    const cardSelect = field(details, 'Model tier').querySelector<HTMLSelectElement>('select')!;
    cardSelect.value = 'frontier';
    cardSelect.dispatchEvent(new Event('change'));
    await app.stable();
    expect(text(app.el.querySelector('.workflow-card__tier'))).toBe('Frontier');

    cardSelect.value = '';
    cardSelect.dispatchEvent(new Event('change'));
    await app.stable();
    expect(app.el.querySelector('.workflow-card__tier')).toBeNull();
  });
});
