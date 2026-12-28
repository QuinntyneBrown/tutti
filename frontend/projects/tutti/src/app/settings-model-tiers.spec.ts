// Traces to: L2-311, L2-040
import { TestBed } from '@angular/core/testing';
import { ToastService } from '@tutti/components';
import { control, dialogTitled, field, text, type } from './testing/dom';
import { FACTORY, JOIN_CODE } from './testing/fixtures';
import { buttonNamed, renderApp } from './testing/render-app';

const TIER_SETTINGS = {
  name: "Ada's MacBook Pro",
  accepting: false,
  slots: 2,
  labels: [],
  agents: [
    {
      name: 'claude',
      defaultModel: 'sonnet',
      timeoutSeconds: 1800,
      tiers: { frontier: 'Astra', 'deep-work': 'Opus', balanced: 'Sonnet', fast: 'Haiku' },
      defaultTiers: { frontier: 'Astra', 'deep-work': 'Opus', balanced: 'Sonnet', fast: 'Haiku' },
    },
    {
      name: 'copilot',
      defaultModel: null,
      timeoutSeconds: null,
      tiers: { frontier: null, 'deep-work': null, balanced: null, fast: null },
      defaultTiers: { frontier: null, 'deep-work': null, balanced: null, fast: null },
    },
  ],
};

const unavailable = { status: 503, statusText: 'Service Unavailable' };

async function openSettings(body: object = TIER_SETTINGS) {
  const app = await renderApp('/settings', { factory: FACTORY });
  await app.node();
  await app.jobs();
  await app.peers([]);
  app.pending('/api/node/settings').forEach((r) => r.flush(body));
  app.pending('/api/factory/join-code').forEach((r) => r.flush({ joinCode: JOIN_CODE }));
  await app.stable();
  return { app, drawer: dialogTitled('This computer')! };
}

const agentGroup = (drawer: HTMLElement, name: string) =>
  drawer.querySelector<HTMLElement>(`.settings__agent[aria-label="${name}"]`)!;

describe('Settings model tiers (L2-311)', () => {
  afterEach(() => {
    TestBed.inject(ToastService).clear();
    document.body.replaceChildren();
  });

  it('shows the four ordered tiers per provider and hides Reset to defaults when unchanged', async () => {
    const { drawer } = await openSettings();
    const claude = agentGroup(drawer, 'claude');
    const labels = [...claude.querySelectorAll('.model-tiers .field__label')].map(text);
    expect(labels).toEqual(['Frontier', 'Deep Work', 'Balanced', 'Fast']);
    expect(control(claude, 'Frontier').value).toBe('Astra');
    expect(control(claude, 'Deep Work').value).toBe('Opus');
    expect(control(claude, 'Balanced').value).toBe('Sonnet');
    expect(control(claude, 'Fast').value).toBe('Haiku');
    expect(claude.querySelector('.model-tiers button')).toBeNull();

    const copilot = agentGroup(drawer, 'copilot');
    expect(control(copilot, 'Frontier').value).toBe('');
    expect(control(copilot, 'Fast').value).toBe('');
    expect(copilot.querySelector('.model-tiers button')).toBeNull();
  });

  it('saves edited and cleared tiers in PUT /api/node/settings and resets to defaults', async () => {
    const { app, drawer } = await openSettings();
    const claude = agentGroup(drawer, 'claude');
    type(control(claude, 'Frontier'), 'Astra-2');
    type(control(claude, 'Fast'), '   ');
    await app.stable();

    expect(buttonNamed(claude, 'Reset to defaults')).toBeTruthy();

    buttonNamed(drawer, 'Save').click();
    await app.stable();
    const [req] = app.pending('/api/node/settings', 'PUT');
    expect(req.request.body.agents[0].tiers).toEqual({
      frontier: 'Astra-2',
      'deep-work': 'Opus',
      balanced: 'Sonnet',
      fast: null,
    });
    // Failed save keeps edits intact.
    req.flush(null, unavailable);
    await app.stable();
    expect(control(claude, 'Frontier').value).toBe('Astra-2');

    // Reset restores defaults in the form without an immediate PUT.
    buttonNamed(claude, 'Reset to defaults').click();
    await app.stable();
    expect(control(claude, 'Frontier').value).toBe('Astra');
    expect(control(claude, 'Fast').value).toBe('Haiku');
    expect(claude.querySelector('.model-tiers button')).toBeNull();
  });

  it('preserves tier edits when moving an agent in priority order', async () => {
    const { app, drawer } = await openSettings();
    const claude = agentGroup(drawer, 'claude');
    type(control(claude, 'Deep Work'), 'Opus-custom');
    await app.stable();

    drawer.querySelector<HTMLButtonElement>('[aria-label="Move claude down"]')!.click();
    await app.stable();
    expect(control(agentGroup(drawer, 'claude'), 'Deep Work').value).toBe('Opus-custom');

    buttonNamed(drawer, 'Save').click();
    await app.stable();
    const [req] = app.pending('/api/node/settings', 'PUT');
    expect(req.request.body.agentPriority).toEqual(['copilot', 'claude']);
    expect(req.request.body.agents[1].tiers['deep-work']).toBe('Opus-custom');
    req.flush(TIER_SETTINGS);
    await app.stable();
  });

  it('renders per-tier 400 validation errors inline and keeps edits', async () => {
    const { app, drawer } = await openSettings();
    const claude = agentGroup(drawer, 'claude');
    type(control(claude, 'Frontier'), 'bad-tier-model');
    buttonNamed(drawer, 'Save').click();
    await app.stable();
    app.pending('/api/node/settings', 'PUT')[0].flush(
      { status: 400, errors: { 'agents[0].tiers.frontier': ['Must be text of at most 128 characters.'] } },
      { status: 400, statusText: 'Bad Request' },
    );
    await app.stable();
    expect(text(field(claude, 'Frontier').querySelector('.field__error'))).toBe(
      'Must be text of at most 128 characters.',
    );
    expect(control(claude, 'Frontier').value).toBe('bad-tier-model');
  });
});
