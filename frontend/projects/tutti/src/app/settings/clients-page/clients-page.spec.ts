// Traces to: L2-059, L2-060, L2-061
import { buttonNamed, renderApp, type RenderedApp } from '../../testing/render-app';
import { control, dialogTitled, text, type } from '../../testing/dom';
import { FakeEventSource } from '../../testing/fake-event-source';

const TOKEN = 'tutti_Ab3dQm8xV2kR5nL0pZ3aW7yD1sH6jF9tB4cE9xY2Lq7';
const unavailable = { status: 503, statusText: 'Service Unavailable' };

const token = (over: object = {}) => ({
  id: '0f8c1c1e-0000-4000-8000-000000000001',
  name: 'Build script',
  prefix: '9f2c',
  createdAt: '2025-03-12T12:00:00Z',
  allowedOrigins: [],
  ...over,
});

/** /settings/clients for a member of Studio, with the token list answered. */
async function clients(list: object[] | null = []) {
  const app = await renderApp('/settings/clients');
  await app.node();
  answerList(app, list);
  await app.stable();
  return app;
}

function answerList(app: RenderedApp, list: object[] | null) {
  app.pending('/api/client-tokens').forEach((r) => (list ? r.flush(list) : r.flush(null, unavailable)));
}

/** A description list as "Term value" lines. */
const facts = (root: Element) => [...root.querySelectorAll('dt')].map((dt) => `${text(dt)} ${text(dt.nextElementSibling)}`);

const rows = (app: RenderedApp) => [...app.el.querySelectorAll<HTMLTableRowElement>('tbody tr')];

describe('Clients settings page', () => {
  afterEach(() => document.body.replaceChildren());

  // L2-059: Clients & network in the factory header opens the Settings page at its own address.
  it('opens from Clients & network in the header, with a way back to the factory', async () => {
    const app = await renderApp('/jobs');
    await app.node();
    buttonNamed(app.el, 'Clients & network').click();
    await app.stable();
    expect(app.router.url).toBe('/settings/clients');
    expect(document.title).toBe('Clients · Settings · Tutti');
    expect(app.el.querySelector('tutti-top-bar')).toBeNull();
    expect(text(app.el.querySelector('h1#settings-title'))).toBe('Clients');
    expect(text(app.el.querySelector('.settings-layout__back'))).toBe('Back to Studio');
    expect(text(app.el.querySelector('.skip-link'))).toBe('Skip to settings');

    app.pending('/api/client-tokens').forEach((r) => r.flush([]));
    buttonNamed(app.el, 'Back to Studio').click();
    await app.stable();
    expect(app.router.url).toBe('/jobs');
  });

  // L2-059 AC1
  it('reads "No clients yet" with New client when there are no tokens', async () => {
    const app = await clients([]);
    expect(app.text('.clients__message-title')).toBe('No clients yet');
    expect(app.text('.clients__message-text')).toContain('Create a token for each program that should send jobs to Studio.');
    expect(app.el.querySelectorAll('.clients__message button').length).toBe(1);
    expect(text(app.el.querySelector('.clients__message button'))).toBe('New client');
    expect(app.el.querySelector('table')).toBeNull();
  });

  it('shows a loading state until the list arrives', async () => {
    const app = await renderApp('/settings/clients');
    await app.node();
    const loading = app.el.querySelector('[aria-label="Loading clients"]')!;
    expect(loading.getAttribute('aria-busy')).toBe('true');
    expect((buttonNamed(app.el, 'New client') as HTMLButtonElement).disabled).toBe(true);
  });

  // L2-059 AC2
  it('creates a client, shows its token once, then lists it as never used', async () => {
    const app = await clients([]);
    buttonNamed(app.el, 'New client').click();
    await app.stable();
    const dialog = dialogTitled('New client')!;
    expect(text(dialog.querySelector('.dialog__description'))).toBe(
      'Name the program this token is for. Tutti shows the token once, right after you create it.',
    );
    type(control(dialog, 'Name'), 'Invoice bot');
    buttonNamed(dialog, 'Create token').click();
    await app.stable();
    expect(text(buttonNamed(dialog, 'Creating…'))).toBe('Creating…');

    const [post] = app.pending('/api/client-tokens', 'POST');
    expect(post.request.body).toEqual({ name: 'Invoice bot' });
    post.flush(
      { id: '0f8c1c1e-0000-4000-8000-000000000002', name: 'Invoice bot', prefix: 'Ab3d', token: TOKEN, createdAt: new Date().toISOString() },
      { status: 201, statusText: 'Created' },
    );
    await app.stable();

    expect(dialogTitled('New client')).toBeNull();
    const shown = dialogTitled('Token for “Invoice bot”')!;
    expect(text(shown.querySelector('.client-token__value'))).toBe(TOKEN);
    expect(text(shown.querySelector('tutti-inline-message'))).toContain("This token won't be shown again.");
    expect(text(buttonNamed(shown, 'Copy'))).toBe('Copy');
    buttonNamed(shown, "I've stored it").click();
    await app.stable();

    expect(dialogTitled('Token for “Invoice bot”')).toBeNull();
    expect(document.body.textContent).not.toContain(TOKEN);
    const [row] = rows(app);
    expect(text(row.querySelector('.clients__name'))).toBe('Invoice bot');
    expect(text(row.querySelector('.clients__meta'))).toBe('tutti_Ab3d… · no web origins');
    expect(text(row.querySelector('.clients__col-used'))).toBe('Never');
    expect(text(row.querySelector('.clients__used-short'))).toBe('Never used');
    expect(text(row.querySelector('tutti-token-status'))).toBe('Never used');
    expect(app.text('.clients__count')).toBe('1 active token');
  });

  it('turns "I\'ve stored it" into Done once the token is copied', async () => {
    const writeText = vi.fn(() => Promise.resolve());
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    const app = await clients([]);
    buttonNamed(app.el, 'New client').click();
    await app.stable();
    type(control(dialogTitled('New client')!, 'Name'), 'Invoice bot');
    buttonNamed(dialogTitled('New client')!, 'Create token').click();
    app.pending('/api/client-tokens', 'POST')[0].flush(
      { id: 'x', name: 'Invoice bot', prefix: 'Ab3d', token: TOKEN, createdAt: new Date().toISOString() },
      { status: 201, statusText: 'Created' },
    );
    await app.stable();
    const shown = dialogTitled('Token for “Invoice bot”')!;
    buttonNamed(shown, 'Copy').click();
    await app.stable();
    expect(writeText).toHaveBeenCalledWith(TOKEN);
    expect(buttonNamed(shown, 'Done').classList).toContain('button--primary');
  });

  // L2-059 AC3
  it('puts a taken name under the field', async () => {
    const app = await clients([token({ name: 'Invoice bot' })]);
    buttonNamed(app.el, 'New client').click();
    await app.stable();
    const dialog = dialogTitled('New client')!;
    type(control(dialog, 'Name'), 'invoice BOT');
    buttonNamed(dialog, 'Create token').click();
    app.pending('/api/client-tokens', 'POST')[0].flush(
      { status: 409, title: 'A client with this name already exists', errors: { name: ['A client with this name already exists'] } },
      { status: 409, statusText: 'Conflict' },
    );
    await app.stable();
    expect(text(dialog.querySelector('.field__error'))).toBe('A client with this name already exists');
    expect(control(dialog, 'Name').getAttribute('aria-invalid')).toBe('true');
    expect(dialogTitled('Token for “invoice BOT”')).toBeNull();
  });

  it('refuses an empty name without a request', async () => {
    const app = await clients([]);
    buttonNamed(app.el, 'New client').click();
    await app.stable();
    const dialog = dialogTitled('New client')!;
    type(control(dialog, 'Name'), '   ');
    buttonNamed(dialog, 'Create token').click();
    await app.stable();
    expect(text(dialog.querySelector('.field__error'))).toBe('Give the client a name.');
    expect(app.pending('/api/client-tokens', 'POST')).toEqual([]);
  });

  it('keeps the name and says so when the node does not answer, or refuses a 51st token', async () => {
    const app = await clients([]);
    buttonNamed(app.el, 'New client').click();
    await app.stable();
    const dialog = dialogTitled('New client')!;
    type(control(dialog, 'Name'), 'Invoice bot');
    buttonNamed(dialog, 'Create token').click();
    app.pending('/api/client-tokens', 'POST')[0].flush(null, unavailable);
    await app.stable();
    expect(text(dialog.querySelector('tutti-inline-message'))).toBe(
      "Couldn't save. The Tutti service on this computer isn't answering — try again in a few seconds.",
    );
    expect(control(dialog, 'Name').value).toBe('Invoice bot');

    buttonNamed(dialog, 'Create token').click();
    app.pending('/api/client-tokens', 'POST')[0].flush(
      { status: 409, title: 'Too many client tokens', detail: 'This computer already has 50 client tokens. Revoke one first.' },
      { status: 409, statusText: 'Conflict' },
    );
    await app.stable();
    expect(text(dialog.querySelector('tutti-inline-message'))).toBe('This computer already has 50 client tokens. Revoke one first.');
  });

  // L2-059 AC7
  it('reads "Couldn\'t load clients" with Try again when the node does not answer', async () => {
    const app = await clients(null);
    const alert = app.el.querySelector('[role="alert"]')!;
    expect(text(alert.querySelector('.clients__message-title'))).toBe("Couldn't load clients");
    expect(text(alert)).toContain('Existing tokens keep working.');
    expect(() => buttonNamed(app.el, 'New client')).toThrow();

    buttonNamed(alert, 'Try again').click();
    await app.stable();
    answerList(app, [token()]);
    await app.stable();
    expect(rows(app).length).toBe(1);
  });

  // L2-059: the table shows each client's name, prefix, origins, dates and status.
  it('lists tokens with their status, dates and web origins', async () => {
    const usedAt = new Date(Date.now() - 2 * 60_000).toISOString();
    const app = await clients([
      token({ lastUsedAt: usedAt, allowedOrigins: ['https://kitchen.local:5173', 'http://192.168.1.40:3000'] }),
      token({ id: 'b', name: 'Release bot', prefix: '0c5a', createdAt: '2025-04-28T12:00:00Z', allowedOrigins: ['https://dash.studio.local'] }),
    ]);
    const [used, never] = rows(app);
    expect(text(used.querySelector('.clients__meta'))).toBe('tutti_9f2c… · 2 web origins');
    expect(text(used.querySelector('.clients__col-created'))).toBe('12 Mar 2025');
    expect(text(used.querySelector('.clients__col-used'))).toBe('2 min ago');
    expect(text(used.querySelector('.clients__used-short'))).toBe('Used 2 min ago');
    expect(text(used.querySelector('tutti-token-status'))).toBe('Active');
    expect(text(never.querySelector('.clients__meta'))).toBe('tutti_0c5a… · 1 web origin');
    expect(text(never.querySelector('tutti-token-status'))).toBe('Never used');
    expect(app.text('.clients__count')).toBe('2 active tokens');
    expect(app.el.querySelector('table caption')?.textContent?.trim()).toBe('Client tokens');
  });

  // L2-060 AC1: a client signing in shows on an open page as used "just now", without a reload.
  it('shows a client that just signed in as used "just now"', async () => {
    const app = await clients([token()]);
    expect(text(rows(app)[0].querySelector('.clients__col-used'))).toBe('Never');
    FakeEventSource.instances.find((s) => s.url === '/api/events')!.changed('client-tokens');
    await new Promise((r) => setTimeout(r, 100));
    await app.stable();
    expect(app.el.querySelector('[aria-busy="true"]')).toBeNull(); // a quiet reload keeps the table
    answerList(app, [token({ lastUsedAt: new Date().toISOString() })]);
    await app.stable();
    const [row] = rows(app);
    expect(text(row.querySelector('.clients__col-used'))).toBe('just now');
    expect(text(row.querySelector('.clients__used-short'))).toBe('Used just now');
    expect(text(row.querySelector('tutti-token-status'))).toBe('Active');
  });

  describe('managing a client (L2-061)', () => {
    const ID = '0f8c1c1e-0000-4000-8000-000000000001';
    const invoice = (over: object = {}) => token({ name: 'Invoice bot', lastUsedAt: new Date().toISOString(), ...over });

    async function drawerFor(list: object[] = [invoice()]) {
      const app = await clients(list);
      const opener = buttonNamed(app.el, 'Invoice bot');
      opener.focus();
      opener.click();
      await app.stable();
      return { app, opener, drawer: dialogTitled('Invoice bot')! };
    }

    it('opens a drawer from the name or Manage with the token prefix, dates and Name field', async () => {
      const { app, drawer } = await drawerFor();
      expect(text(drawer.querySelector('tutti-token-status'))).toBe('Active');
      expect(facts(drawer)).toEqual(['Token tutti_9f2c…', 'Created 12 Mar 2025', 'Last used just now']);
      expect(control(drawer, 'Name').value).toBe('Invoice bot');
      expect([...drawer.querySelectorAll('.drawer__footer button')].map(text)).toEqual(['Revoke token', 'Cancel', 'Save changes']);
      buttonNamed(drawer, 'Cancel').click();
      await app.stable();
      expect(dialogTitled('Invoice bot')).toBeNull();

      buttonNamed(app.el, 'Manage Invoice bot').click();
      await app.stable();
      expect(dialogTitled('Invoice bot')).not.toBeNull();
    });

    // L2-061 AC1
    it('renames a client: the row shows the new name and "Changes saved" appears', async () => {
      const { app, drawer } = await drawerFor();
      type(control(drawer, 'Name'), '  Billing bot ');
      buttonNamed(drawer, 'Save changes').click();
      await app.stable();
      expect(text(buttonNamed(drawer, 'Saving…'))).toBe('Saving…');
      const [req] = app.pending(`/api/client-tokens/${ID}`, 'PATCH');
      expect(req.request.body).toEqual({ name: 'Billing bot' });
      req.flush(invoice({ name: 'Billing bot' }));
      await app.stable();

      expect(dialogTitled('Invoice bot')).toBeNull();
      expect(text(rows(app)[0].querySelector('.clients__name'))).toBe('Billing bot');
      expect(app.text('tutti-toast-region .toast__title')).toBe('Changes saved');
      expect(app.text('tutti-toast-region .toast__text')).toBe('Billing bot');
    });

    it('keeps the drawer open with the reason when a rename is refused', async () => {
      const { app, drawer } = await drawerFor();
      type(control(drawer, 'Name'), ' ');
      buttonNamed(drawer, 'Save changes').click();
      await app.stable();
      expect(app.pending(`/api/client-tokens/${ID}`, 'PATCH')).toEqual([]);
      expect(text(drawer.querySelector('.field__error'))).toBe('Give the client a name.');

      type(control(drawer, 'Name'), 'Release bot');
      buttonNamed(drawer, 'Save changes').click();
      await app.stable();
      app.pending(`/api/client-tokens/${ID}`, 'PATCH')[0].flush(
        { errors: { name: ['A client with this name already exists'] } },
        { status: 409, statusText: 'Conflict' },
      );
      await app.stable();
      expect(text(drawer.querySelector('.field__error'))).toBe('A client with this name already exists');

      buttonNamed(drawer, 'Save changes').click();
      await app.stable();
      app.pending(`/api/client-tokens/${ID}`, 'PATCH')[0].flush(null, unavailable);
      await app.stable();
      expect(text(drawer.querySelector('tutti-inline-message'))).toContain("Couldn't save.");
      expect(control(drawer, 'Name').value).toBe('Release bot');
      expect(dialogTitled('Invoice bot')).not.toBeNull();
    });

    // L2-061 AC2
    it('asks before revoking, and Keep token goes back to the drawer', async () => {
      const { app, drawer } = await drawerFor();
      const revokeButton = buttonNamed(drawer, 'Revoke token');
      revokeButton.focus();
      revokeButton.click();
      await app.stable();
      const dialog = dialogTitled('Revoke “Invoice bot”?')!;
      expect(text(dialog.querySelector('tutti-dialog-text'))).toContain(
        'Invoice bot stops working at once: every request it sends with this token is refused. Jobs it already sent keep running.',
      );
      expect(document.activeElement).toBe(buttonNamed(dialog, 'Keep token'));

      buttonNamed(dialog, 'Keep token').click();
      await app.stable();
      await new Promise((r) => setTimeout(r));
      expect(dialogTitled('Revoke “Invoice bot”?')).toBeNull();
      expect(dialogTitled('Invoice bot')).not.toBeNull();
      expect(app.pending(`/api/client-tokens/${ID}`, 'DELETE')).toEqual([]);
      expect(document.activeElement).toBe(revokeButton); // AC6: the dialog returns focus to the drawer
    });

    // L2-061 AC3, AC6
    it('revokes after confirming: the row shows Revoked with today, "Token revoked" appears, and focus returns to the row', async () => {
      const { app, opener, drawer } = await drawerFor();
      buttonNamed(drawer, 'Revoke token').click();
      await app.stable();
      const dialog = dialogTitled('Revoke “Invoice bot”?')!;
      buttonNamed(dialog, 'Revoke token').click();
      await app.stable();
      expect(text(buttonNamed(dialog, 'Revoking…'))).toBe('Revoking…');
      const now = new Date().toISOString();
      app.pending(`/api/client-tokens/${ID}`, 'DELETE')[0].flush(invoice({ revokedAt: now }));
      await app.stable();
      await new Promise((r) => setTimeout(r));

      expect(dialogTitled('Revoke “Invoice bot”?')).toBeNull();
      expect(dialogTitled('Invoice bot')).toBeNull();
      const [row] = rows(app);
      expect(row.classList).toContain('clients__row--revoked');
      const today = new Date(now).toLocaleDateString('en-GB', { day: 'numeric', month: 'short', year: 'numeric' });
      expect(text(row.querySelector('tutti-token-status'))).toBe(`Revoked ${today}`);
      expect(app.text('.clients__count')).toBe('0 active tokens · 1 revoked');
      expect(app.text('tutti-toast-region .toast__title')).toBe('Token revoked');
      expect(app.text('tutti-toast-region .toast__text')).toBe('Invoice bot can no longer send jobs.');
      expect(document.activeElement).toBe(opener);
    });

    it('keeps the token when revoking fails', async () => {
      const { app, drawer } = await drawerFor();
      buttonNamed(drawer, 'Revoke token').click();
      await app.stable();
      const dialog = dialogTitled('Revoke “Invoice bot”?')!;
      buttonNamed(dialog, 'Revoke token').click();
      await app.stable();
      app.pending(`/api/client-tokens/${ID}`, 'DELETE')[0].flush(null, unavailable);
      await app.stable();
      expect(text(dialog.querySelector('tutti-inline-message'))).toContain("Couldn't save.");
      expect(text(rows(app)[0].querySelector('tutti-token-status'))).toBe('Active');
    });

    it('shows a revoked client read-only, with its revoked date, the note and Close', async () => {
      const { app, drawer } = await drawerFor([invoice({ revokedAt: '2025-04-21T09:00:00Z' })]);
      expect(facts(drawer)).toContain('Revoked 21 Apr 2025');
      expect(text(drawer.querySelector('tutti-inline-message'))).toBe(
        'This token was revoked. Requests that use it are refused. It stays listed so you can see what stopped working.',
      );
      expect(drawer.querySelector('input')).toBeNull();
      expect([...drawer.querySelectorAll('.drawer__footer button')].map(text)).toEqual(['Close']);
      buttonNamed(drawer, 'Close').click();
      await app.stable();
      expect(dialogTitled('Invoice bot')).toBeNull();
    });

    it('says that revoked tokens stay listed', async () => {
      const app = await clients([invoice()]);
      expect(app.text('.clients__note')).toBe(
        'Revoked tokens stay listed so you can see what stopped working and when. Requests that use them are refused.',
      );
    });
  });
});

