// Traces to: L2-263 (AC2, AC3, AC4, AC6), L2-040
import { TestBed } from '@angular/core/testing';
import { ToastService } from '@tutti/components';
import { buttonNamed, renderApp } from './testing/render-app';
import { FACTORY, JOIN_CODE } from './testing/fixtures';
import { control, dialogTitled, field, text, type } from './testing/dom';

const BASE_SETTINGS = {
  name: "Ada's MacBook Pro",
  accepting: false,
  slots: 2,
  kinds: ['spec', 'design', 'implement', 'test', 'review'],
  labels: ['label:large-disk'],
};

const switchNamed = (root: ParentNode, name: string) =>
  root.querySelector<HTMLButtonElement>(`button[role="switch"][aria-label="${name}"]`)!;

async function openSettings(agents: { name: string; defaultModel?: string | null; timeoutSeconds?: number | null }[]) {
  const app = await renderApp('/settings', { factory: FACTORY });
  await app.node();
  await app.jobs();
  await app.peers([]);
  app.pending('/api/node/settings').forEach((r) => r.flush({ ...BASE_SETTINGS, agents }));
  app.pending('/api/factory/join-code').forEach((r) => r.flush({ joinCode: JOIN_CODE }));
  await app.stable();
  return { app, drawer: dialogTitled('This computer')! };
}

describe('Agent run timeout in Settings (L2-263)', () => {
  afterEach(() => {
    TestBed.inject(ToastService).clear();
    document.body.replaceChildren();
  });

  // L2-263 AC2–AC3: starts off when null, prefills 1800 when toggled on, remembers draft and clears to null when off.
  it('leaves agent timeout off by default, prefills 1800 when enabled, and clears to null when turned off', async () => {
    const { app, drawer } = await openSettings([{ name: 'claude', defaultModel: 'sonnet', timeoutSeconds: null }]);
    const toggle = switchNamed(drawer, 'Stop claude after a time limit');
    expect(toggle.getAttribute('aria-checked')).toBe('false');
    expect([...drawer.querySelectorAll('.field__label')].some((l) => text(l) === 'Timeout (seconds)')).toBe(false);

    toggle.click();
    await app.stable();
    expect(toggle.getAttribute('aria-checked')).toBe('true');
    expect(control(drawer, 'Timeout (seconds)').value).toBe('1800');

    type(control(drawer, 'Timeout (seconds)'), '900');
    toggle.click();
    await app.stable();
    expect(toggle.getAttribute('aria-checked')).toBe('false');
    expect([...drawer.querySelectorAll('.field__label')].some((l) => text(l) === 'Timeout (seconds)')).toBe(false);

    // Toggling back on before saving remembers the last entered value.
    toggle.click();
    await app.stable();
    expect(control(drawer, 'Timeout (seconds)').value).toBe('900');

    // Turning back off saves timeoutSeconds: null.
    toggle.click();
    await app.stable();
    buttonNamed(drawer, 'Save').click();
    await app.stable();
    const [req] = app.pending('/api/node/settings', 'PUT');
    expect(req.request.body.agents).toEqual([{ name: 'claude', defaultModel: 'sonnet', timeoutSeconds: null }]);
    req.flush({ ...BASE_SETTINGS, agents: [{ name: 'claude', defaultModel: 'sonnet', timeoutSeconds: null }] });
    await app.stable();
  });

  // L2-263 AC4: invalid timeout marks only that agent's field, prevents Save, and focuses it.
  it('validates enabled agent timeouts between 60 and 14,400 seconds per agent', async () => {
    const { app, drawer } = await openSettings([
      { name: 'codex', timeoutSeconds: 1800 },
      { name: 'claude', defaultModel: 'sonnet', timeoutSeconds: 1800 },
    ]);
    const groups = [...drawer.querySelectorAll<HTMLElement>('.settings__agent')];
    const codexGroup = groups[0];
    const claudeGroup = groups[1];
    type(control(claudeGroup, 'Timeout (seconds)'), '30');
    buttonNamed(drawer, 'Save').click();
    await app.stable();

    expect(app.pending('/api/node/settings', 'PUT')).toEqual([]);
    expect(text(field(claudeGroup, 'Timeout (seconds)').querySelector('.field__error'))).toBe(
      'Enter a whole number of seconds from 60 to 14,400.',
    );
    expect(field(codexGroup, 'Timeout (seconds)').querySelector('.field__error')).toBeNull();
    expect(document.activeElement).toBe(control(claudeGroup, 'Timeout (seconds)'));
  });

  // L2-263 AC4: server 400 indexed error maps only to that agent's field.
  it('maps server indexed agent timeout errors to the matching agent', async () => {
    const { app, drawer } = await openSettings([
      { name: 'codex', timeoutSeconds: 1800 },
      { name: 'claude', defaultModel: 'sonnet', timeoutSeconds: 1800 },
    ]);
    buttonNamed(drawer, 'Save').click();
    await app.stable();
    app
      .pending('/api/node/settings', 'PUT')[0]
      .flush(
        { status: 400, errors: { 'agents[1].timeoutSeconds': ['Must be a whole number of seconds from 60 to 14,400.'] } },
        { status: 400, statusText: 'Bad Request' },
      );
    await app.stable();
    const groups = [...drawer.querySelectorAll<HTMLElement>('.settings__agent')];
    expect(field(groups[0], 'Timeout (seconds)').querySelector('.field__error')).toBeNull();
    expect(text(field(groups[1], 'Timeout (seconds)').querySelector('.field__error'))).toBe(
      'Must be a whole number of seconds from 60 to 14,400.',
    );
  });
});
