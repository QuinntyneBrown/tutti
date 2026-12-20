// Traces to: L2-040, L2-049, L2-024, L2-006, L2-007
import { TestBed } from '@angular/core/testing';
import { ToastService } from '@tutti/components';
import { buttonNamed, renderApp, type RenderedApp } from '../../testing/render-app';
import { FACTORY, JOIN_CODE, at } from '../../testing/fixtures';
import { control, dialogTitled, field, text, type } from '../../testing/dom';

const SETTINGS = {
  name: "Ada's MacBook Pro",
  accepting: false,
  slots: 2,
  kinds: ['spec', 'design', 'implement', 'test', 'review'],
  labels: ['label:large-disk'],
  agents: [{ name: 'claude', defaultModel: 'sonnet', timeoutSeconds: 1800 }],
};

const notFound = { status: 404, statusText: 'Not Found' };

/** /settings over the factory page of a member of Studio, every request answered. */
async function settings(opts: { settings?: object | null; factory?: object | null } = {}) {
  const factory = opts.factory === undefined ? FACTORY : opts.factory;
  const app = await renderApp('/settings', { factory, membershipServed: !!factory });
  await app.node();
  await app.jobs();
  answerSettings(app, opts.settings === undefined ? SETTINGS : opts.settings);
  app.pending('/api/factory/join-code').forEach((r) => r.flush({ joinCode: JOIN_CODE }));
  await app.stable();
  return { app, drawer: dialogTitled('This computer')! };
}

function answerSettings(app: RenderedApp, body: object | null) {
  app.pending('/api/node/settings').forEach((r) => (body ? r.flush(body) : r.flush(null, notFound)));
}

const switchNamed = (root: ParentNode, name: string) =>
  root.querySelector<HTMLButtonElement>(`button[role="switch"][aria-label="${name}"]`)!;

describe('Settings drawer', () => {
  afterEach(() => {
    TestBed.inject(ToastService).clear();
    document.body.replaceChildren();
  });

  // L2-040: Settings in the header opens the drawer at /settings over the factory page.
  it('opens from the header at /settings', async () => {
    const app = await renderApp('/jobs');
    await app.node();
    buttonNamed(app.el, 'Settings for this computer').click();
    await app.stable();
    expect(app.router.url).toBe('/settings');
    const drawer = dialogTitled('This computer')!;
    expect(text(drawer.querySelector('.drawer__eyebrow'))).toBe('Settings');
    expect(app.el.querySelector('main#main.factory-layout')).not.toBeNull();
    expect(document.title).toBe('Settings · Tutti');
  });

  it("shows this computer's settings and its factory", async () => {
    const { drawer } = await settings();
    expect(control(drawer, 'Computer name').value).toBe("Ada's MacBook Pro");
    expect(text(field(drawer, 'Computer name').querySelector('.field__help'))).toBe('Other computers in Studio see this name.');
    expect(switchNamed(drawer, 'Accept jobs from Studio').getAttribute('aria-checked')).toBe('false');
    expect(text(drawer.querySelector('.setting-row__help'))).toBe('Pausing never stops a running job.');
    expect(text(control(drawer, 'Jobs at the same time').querySelector('[aria-checked="true"]'))).toBe('2');
    const kinds = [...control(drawer, 'Kinds of job').querySelectorAll('button')];
    expect(kinds.map(text)).toEqual(['spec', 'design', 'implement', 'test', 'review', 'custom']);
    expect(kinds.map((k) => k.getAttribute('aria-pressed'))).toEqual(['true', 'true', 'true', 'true', 'true', 'false']);
    expect([...field(drawer, 'Labels').querySelectorAll('.tag-input__tag')].map(text)).toEqual(['label:large-disk']);
    expect(text(drawer.querySelector('.agent-check__name'))).toBe('claude');
    expect(text(drawer.querySelector('.agent-check__detail'))).toBe('2.1.4 · /opt/homebrew/bin/claude · checked 14:02');
    expect(control(drawer, 'Default model').value).toBe('sonnet');
    expect(control(drawer, 'Timeout (seconds)').value).toBe('1800');
    const facts = [...drawer.querySelectorAll('dl > div')].map((d) => `${text(d.querySelector('dt'))} ${text(d.querySelector('dd'))}`);
    expect(facts).toEqual(['Name Studio', 'Members 1 computer']);
    expect(text(drawer.querySelector('.join-code__value'))).toMatch(/^[•-]+$/);
    expect(buttonNamed(drawer, 'Rotate secret')).toBeTruthy();
    expect(buttonNamed(drawer, 'Leave factory')).toBeTruthy();
  });

  // Until the node serves GET /api/node/settings (issue 047), the drawer starts from /api/node and the spec's defaults.
  it("starts from this computer's identity and the defaults when the node has no settings API", async () => {
    const { drawer } = await settings({ settings: null });
    expect(control(drawer, 'Computer name').value).toBe("Ada's MacBook Pro");
    expect(switchNamed(drawer, 'Accept jobs from Studio').getAttribute('aria-checked')).toBe('false');
    expect(text(control(drawer, 'Jobs at the same time').querySelector('[aria-checked="true"]'))).toBe('1');
    expect([...control(drawer, 'Kinds of job').querySelectorAll('[aria-pressed="true"]')].length).toBe(6);
  });

  // L2-040 (1-64 characters), invalid state
  it('keeps an empty name from being saved', async () => {
    const { app, drawer } = await settings();
    type(control(drawer, 'Computer name'), ' ');
    buttonNamed(drawer, 'Save').click();
    await app.stable();
    expect(app.pending('/api/node/settings', 'PUT')).toEqual([]);
    expect(text(field(drawer, 'Computer name').querySelector('.field__error'))).toBe('Use 1 to 64 characters.');
    expect(document.activeElement).toBe(control(drawer, 'Computer name'));
  });

  // L2-040 AC1, L2-024: busy, then saved
  it('saves the settings with PUT /api/node/settings and closes', async () => {
    const { app, drawer } = await settings();
    type(control(drawer, 'Computer name'), "Ada's MacBook ");
    buttonNamed(drawer, '4').click();
    buttonNamed(drawer, 'review').click();
    type(control(drawer, 'Default model'), 'opus');
    buttonNamed(drawer, 'Save').click();
    await app.stable();
    const [req] = app.pending('/api/node/settings', 'PUT');
    expect(req.request.body).toEqual({
      name: "Ada's MacBook",
      slots: 4,
      kinds: ['spec', 'design', 'implement', 'test'],
      labels: ['label:large-disk'],
      agents: [{ name: 'claude', defaultModel: 'opus', timeoutSeconds: 1800 }],
    });
    expect(text(drawer.querySelector('.drawer__footer .button--primary'))).toBe('Saving…');
    req.flush({ ...SETTINGS, name: "Ada's MacBook" });
    await app.stable();
    expect(app.router.url).toBe('/jobs');
    expect(app.text('tutti-toast-region .toast__title')).toBe('Settings saved');
    expect(app.pending('/api/node').length).toBe(1);
  });

  // Failed state, never a fake success: the node does not serve the API yet (issue 047).
  it('keeps the changes and says so honestly when the node cannot save settings yet', async () => {
    const { app, drawer } = await settings({ settings: null });
    type(control(drawer, 'Computer name'), 'Ada');
    buttonNamed(drawer, 'Save').click();
    await app.stable();
    app.pending('/api/node/settings', 'PUT')[0].flush(null, notFound);
    await app.stable();
    expect(text(drawer.querySelector('.inline-message--danger'))).toBe(
      "Settings weren't saved. This version of Tutti can't change these settings yet. Your changes are still here.",
    );
    expect(control(drawer, 'Computer name').value).toBe('Ada');
    expect(app.router.url).toBe('/settings');
  });

  it('shows the API field errors next to their fields', async () => {
    const { app, drawer } = await settings();
    buttonNamed(drawer, 'Save').click();
    await app.stable();
    app
      .pending('/api/node/settings', 'PUT')[0]
      .flush({ status: 400, errors: { slots: ['Use 1 to 8 slots.'] } }, { status: 400, statusText: 'Bad Request' });
    await app.stable();
    expect(text(field(drawer, 'Jobs at the same time').querySelector('.field__error'))).toBe('Use 1 to 8 slots.');
  });

  describe('Accept jobs (L2-049)', () => {
    // AC2: accepting turns on only after "I understand, accept jobs".
    it('asks for consent before turning accepting on', async () => {
      const { app, drawer } = await settings();
      switchNamed(drawer, 'Accept jobs from Studio').click();
      await app.stable();
      const consent = dialogTitled('Let Studio run jobs on this computer?')!;
      expect(text(consent.querySelector('.dialog__description'))).toBe(
        'Anyone in Studio can queue a job that runs here, with your local sign-ins.',
      );
      expect(consent.querySelectorAll('.consent-list li').length).toBe(3);
      expect(switchNamed(drawer, 'Accept jobs from Studio').getAttribute('aria-checked')).toBe('false');
      expect(document.activeElement).toBe(buttonNamed(consent, 'Not now'));

      buttonNamed(consent, 'I understand, accept jobs').click();
      await app.stable();
      const [req] = app.pending('/api/node/settings', 'PUT');
      expect(req.request.body).toEqual({ accepting: true });
      req.flush({ ...SETTINGS, accepting: true });
      await app.stable();
      expect(dialogTitled('Let Studio run jobs on this computer?')).toBeNull();
      expect(switchNamed(drawer, 'Accept jobs from Studio').getAttribute('aria-checked')).toBe('true');
    });

    // MP AcceptJobsDialog busy state: while the node answers, confirm is busy and Not now is disabled.
    it('is busy while the node turns accepting on', async () => {
      const { app, drawer } = await settings();
      switchNamed(drawer, 'Accept jobs from Studio').click();
      await app.stable();
      const consent = dialogTitled('Let Studio run jobs on this computer?')!;
      buttonNamed(consent, 'I understand, accept jobs').click();
      await app.stable();
      expect(buttonNamed(consent, 'I understand, accept jobs').getAttribute('aria-busy')).toBe('true');
      expect(buttonNamed(consent, 'Not now').hasAttribute('disabled')).toBe(true);
      app.pending('/api/node/settings', 'PUT')[0].flush({ ...SETTINGS, accepting: true });
      await app.stable();
      expect(switchNamed(drawer, 'Accept jobs from Studio').getAttribute('aria-checked')).toBe('true');
    });

    it('stays off with "Not now"', async () => {
      const { app, drawer } = await settings();
      switchNamed(drawer, 'Accept jobs from Studio').click();
      await app.stable();
      buttonNamed(dialogTitled('Let Studio run jobs on this computer?')!, 'Not now').click();
      await app.stable();
      expect(app.pending('/api/node/settings', 'PUT')).toEqual([]);
      expect(switchNamed(drawer, 'Accept jobs from Studio').getAttribute('aria-checked')).toBe('false');
    });

    it('stays off and says so when the node cannot turn accepting on yet', async () => {
      const { app, drawer } = await settings();
      switchNamed(drawer, 'Accept jobs from Studio').click();
      await app.stable();
      const consent = dialogTitled('Let Studio run jobs on this computer?')!;
      buttonNamed(consent, 'I understand, accept jobs').click();
      await app.stable();
      app.pending('/api/node/settings', 'PUT')[0].flush(null, notFound);
      await app.stable();
      expect(text(consent.querySelector('.inline-message--danger'))).toBe(
        "Accepting is still off. This version of Tutti can't change it yet.",
      );
      expect(switchNamed(drawer, 'Accept jobs from Studio').getAttribute('aria-checked')).toBe('false');
    });
  });

  // L2-040 AC4
  it('re-runs the agent probe with Check again', async () => {
    const { app, drawer } = await settings();
    buttonNamed(drawer, 'Check again').click();
    await app.stable();
    app.pending('/api/node/agents/probe', 'POST')[0].flush([
      { name: 'claude', installed: true, path: '/usr/local/bin/claude', version: '2.2.0', checkedAt: at(14, 30) },
    ]);
    await app.stable();
    expect(text(drawer.querySelector('.agent-check__detail'))).toBe('2.2.0 · /usr/local/bin/claude · checked 14:30');
  });

  // L2-040 AC3: the masked code is revealed (the 60 s re-mask is tested in the library).
  it('reveals the join code', async () => {
    const { app, drawer } = await settings();
    buttonNamed(drawer, 'Reveal').click();
    await app.stable();
    expect(text(drawer.querySelector('.join-code__value'))).toBe(JOIN_CODE);
  });

  // L2-040 AC2, L2-006 AC2
  describe('Leave factory', () => {
    async function openLeave() {
      const ctx = await settings();
      buttonNamed(ctx.drawer, 'Leave factory').click();
      await ctx.app.stable();
      return { ...ctx, leave: dialogTitled('Leave Studio?')! };
    }

    it('warns how many running jobs go back to the queue and leaves only after confirming', async () => {
      const { app, leave } = await openLeave();
      expect([...leave.querySelectorAll('.dialog__text p')].map(text)).toEqual([
        'This computer stops syncing with Studio and forgets its jobs and join code.',
        "1 job running here, Implement CSV invoice export endpoint, goes back to the queue for another computer. To come back you'll need a new join code.",
      ]);
      expect(document.activeElement).toBe(buttonNamed(leave, 'Stay in Studio'));
      expect(app.pending('/api/factory/leave', 'POST')).toEqual([]);

      buttonNamed(leave, 'Leave factory').click();
      await app.stable();
      const [req] = app.pending('/api/factory/leave', 'POST');
      expect(req.request.body).toEqual({ runningJobs: 'requeue' });
      expect(text(leave.querySelector('.dialog__footer .button--danger'))).toBe('Leaving…');
      req.flush(null, { status: 204, statusText: 'No Content' });
      await app.stable();
      expect(app.router.url).toBe('/welcome');
      expect(app.text('tutti-toast-region .toast__title')).toBe('Left Studio');
    });

    it('stays in the factory and says so when the node cannot leave yet', async () => {
      const { app, leave } = await openLeave();
      buttonNamed(leave, 'Leave factory').click();
      await app.stable();
      app.pending('/api/factory/leave', 'POST')[0].flush(null, notFound);
      await app.stable();
      expect(text(leave.querySelector('.inline-message--danger'))).toBe(
        "This computer is still in Studio. This version of Tutti can't leave a factory yet.",
      );
      expect(app.router.url).toBe('/settings');
    });
  });

  // L2-007
  it('rotates the secret and shows the new join code', async () => {
    const { app, drawer } = await settings();
    buttonNamed(drawer, 'Rotate secret').click();
    await app.stable();
    app.pending('/api/factory/rotate-secret', 'POST')[0].flush(null, { status: 204, statusText: 'No Content' });
    await app.stable();
    expect(app.text('tutti-toast-region .toast__title')).toBe('Secret rotated');
    expect(app.pending('/api/factory/join-code').length).toBe(1);
  });

  it('says so when the node cannot rotate the secret yet', async () => {
    const { app, drawer } = await settings();
    buttonNamed(drawer, 'Rotate secret').click();
    await app.stable();
    app.pending('/api/factory/rotate-secret', 'POST')[0].flush(null, notFound);
    await app.stable();
    expect(app.text('tutti-toast-region .toast__title')).toBe("The secret wasn't rotated");
    expect(app.text('tutti-toast-region .toast__text')).toBe("This version of Tutti can't rotate the factory secret yet.");
  });

  // Before membership is served (issue 040), this computer is its own factory: nothing to share or leave.
  it("shows no join code, rotation or leaving for this computer's own factory", async () => {
    const { app, drawer } = await settings({ factory: null });
    expect(app.pending('/api/factory/join-code')).toEqual([]);
    expect(switchNamed(drawer, 'Accept jobs from other computers')).not.toBeNull();
    expect(drawer.querySelector('tutti-join-code')).toBeNull();
    expect([...drawer.querySelectorAll('button')].some((b) => text(b) === 'Leave factory')).toBe(false);
    expect(text(drawer.querySelector('.settings__factory-note'))).toBe(
      "This computer isn't in a shared factory yet. Creating and joining factories comes with a later version of Tutti.",
    );
  });

  it('closes to /jobs with Cancel', async () => {
    const { app, drawer } = await settings();
    buttonNamed(drawer, 'Cancel').click();
    await app.stable();
    expect(app.router.url).toBe('/jobs');
  });
});
