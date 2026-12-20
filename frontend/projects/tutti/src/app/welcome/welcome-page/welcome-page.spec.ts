// Traces to: L2-035, L2-004, L2-005
import { TestBed } from '@angular/core/testing';
import { ToastService } from '@tutti/components';
import { buttonNamed, renderApp } from '../../testing/render-app';
import { FACTORY, JOIN_CODE } from '../../testing/fixtures';
import { control, dialogTitled, field, text, type } from '../../testing/dom';

/** The welcome page of a computer that is in no factory, with the membership API served. */
async function welcome() {
  const app = await renderApp('/welcome', { membershipServed: true });
  await app.node();
  return app;
}

describe('Welcome page', () => {
  afterEach(() => {
    TestBed.inject(ToastService).clear();
    document.body.replaceChildren();
  });

  describe('redirects', () => {
    // L2-035 AC1
    it('sends every route to /welcome when this computer is in no factory', async () => {
      const app = await renderApp('/jobs', { membershipServed: true });
      expect(app.router.url).toBe('/welcome');
    });

    it('sends /welcome to /jobs when this computer is in a factory', async () => {
      const app = await renderApp('/welcome', { factory: FACTORY, membershipServed: true });
      expect(app.router.url).toBe('/jobs');
    });

    // TODO(issue 040): until the node serves GET /api/factory, its 404 means "this computer's own factory".
    it('keeps /jobs while the node does not serve membership yet', async () => {
      const app = await renderApp('/jobs');
      expect(app.router.url).toBe('/jobs');
      expect(app.pending('/api/factory')).toEqual([]);
    });

    it('names the factory in the header once this computer is a member', async () => {
      const app = await renderApp('/jobs', { factory: FACTORY, membershipServed: true });
      await app.node();
      expect(app.text('h1.topbar__factory-name')).toBe('Studio');
    });
  });

  // L2-035: the MP Welcome screen on the library parts.
  it('shows the welcome bar, the heading, both choices and the nearby factories', async () => {
    const app = await welcome();
    const header = app.el.querySelector('header.topbar')!;
    expect(header.querySelector('.topbar__factory-name')).toBeNull();
    expect(header.querySelectorAll('button').length).toBe(1);
    const main = app.el.querySelector('main#main.welcome')!;
    expect(text(main.querySelector('h1'))).toBe('Pool your computers into one software factory');
    expect(text(main.querySelector('.welcome__lead'))).toBe(
      'Every computer on this Wi-Fi that joins your factory can pick up agent jobs. No server, no setup beyond a join code.',
    );
    expect([...main.querySelectorAll('.choice-cards__title')].map(text)).toEqual(['Create a factory', 'Join a factory']);
    expect([...main.querySelectorAll('.choice-cards__action')].map(text)).toEqual(['Create a factory', 'Join with a code']);
    expect(text(main.querySelector('.nearby__title'))).toBe('Factories on this network');
    // No API lists the factories announced on the network yet (issues 032, 040).
    expect(text(main.querySelector('.nearby__empty'))).toContain('No factories found on this network yet.');
    expect(text(main.querySelector('.nearby__listen'))).toBe('listening on 239.255.77.77:47700');
    expect(document.title).toBe('Welcome · Tutti');
  });

  describe('Create a factory', () => {
    async function openCreate() {
      const app = await welcome();
      buttonNamed(app.el, 'Create a factory').click();
      await app.stable();
      const dialog = dialogTitled('Create a factory')!;
      return { app, dialog };
    }

    it('asks for the factory name, with focus on it', async () => {
      const { dialog } = await openCreate();
      expect(text(dialog.querySelector('.dialog__description'))).toBe(
        "Start a factory on this computer. You'll get a join code for the others.",
      );
      expect(text(field(dialog, 'Factory name').querySelector('.field__help'))).toBe(
        "Everyone who joins sees this name. You can't rename it later.",
      );
      expect(document.activeElement).toBe(control(dialog, 'Factory name'));
    });

    // L2-004 AC2, invalid state
    it('keeps an empty name from being sent', async () => {
      const { app, dialog } = await openCreate();
      type(control(dialog, 'Factory name'), '   ');
      buttonNamed(dialog, 'Create factory').click();
      await app.stable();
      expect(app.pending('/api/factory', 'POST')).toEqual([]);
      expect(text(field(dialog, 'Factory name').querySelector('.field__error'))).toBe('Enter a name of 1 to 64 characters.');
      expect(document.activeElement).toBe(control(dialog, 'Factory name'));
    });

    // L2-004 AC1, busy state, then the factory page
    it('creates the factory and lands on /jobs', async () => {
      const { app, dialog } = await openCreate();
      type(control(dialog, 'Factory name'), ' Studio ');
      buttonNamed(dialog, 'Create factory').click();
      await app.stable();
      const [req] = app.pending('/api/factory', 'POST');
      expect(req.request.body).toEqual({ name: 'Studio' });
      expect(text(dialog.querySelector('.dialog__footer .button--primary'))).toBe('Creating…');
      req.flush(FACTORY, { status: 201, statusText: 'Created' });
      await app.stable();
      expect(app.router.url).toBe('/jobs');
      expect(app.text('tutti-toast-region .toast__title')).toBe('Created Studio');
    });

    // Failed state: the node does not serve the API yet (issue 038).
    it('says so honestly when this computer cannot create factories yet', async () => {
      const { app, dialog } = await openCreate();
      type(control(dialog, 'Factory name'), 'Studio');
      buttonNamed(dialog, 'Create factory').click();
      await app.stable();
      app.pending('/api/factory', 'POST')[0].flush(null, { status: 404, statusText: 'Not Found' });
      await app.stable();
      expect(text(dialog.querySelector('.inline-message--danger'))).toBe(
        "The factory wasn't created. This version of Tutti can't create factories yet. Nothing was changed.",
      );
      expect(app.router.url).toBe('/welcome');
    });

    // L2-004 AC3
    it('explains a 409 as already being in a factory', async () => {
      const { app, dialog } = await openCreate();
      type(control(dialog, 'Factory name'), 'Studio');
      buttonNamed(dialog, 'Create factory').click();
      await app.stable();
      app.pending('/api/factory', 'POST')[0].flush(null, { status: 409, statusText: 'Conflict' });
      await app.stable();
      expect(text(dialog.querySelector('.inline-message--danger'))).toBe(
        "The factory wasn't created. This computer is already in a factory.",
      );
    });
  });

  describe('Join with a code', () => {
    async function openJoin() {
      const app = await welcome();
      buttonNamed(app.el, 'Join with a code').click();
      await app.stable();
      const dialog = dialogTitled('Join a factory')!;
      return { app, dialog };
    }

    async function submit(app: Awaited<ReturnType<typeof welcome>>, dialog: HTMLElement, code = JOIN_CODE) {
      type(control<HTMLTextAreaElement>(dialog, 'Join code'), code);
      buttonNamed(dialog, 'Join').click();
      await app.stable();
      return app.pending('/api/factory/join', 'POST')[0];
    }

    it('asks for the join code in a mono field, with focus on it', async () => {
      const { dialog } = await openJoin();
      const code = control<HTMLTextAreaElement>(dialog, 'Join code');
      expect(code.tagName).toBe('TEXTAREA');
      expect(document.activeElement).toBe(code);
    });

    // L2-035 AC2
    it('joins, lands on /jobs and says "Joined <factory name>"', async () => {
      const { app, dialog } = await openJoin();
      const req = await submit(app, dialog, ` ${JOIN_CODE} `);
      expect(req.request.body).toEqual({ joinCode: JOIN_CODE });
      expect(text(dialog.querySelector('.dialog__footer .button--primary'))).toBe('Joining…');
      req.flush(FACTORY);
      await app.stable();
      expect(app.router.url).toBe('/jobs');
      expect(app.text('tutti-toast-region .toast__title')).toBe('Joined Studio');
    });

    // L2-035 AC3, L2-005 AC3
    it('shows the invalid code inline and moves focus to the field', async () => {
      const { app, dialog } = await openJoin();
      const req = await submit(app, dialog, JOIN_CODE.replace('9XQ2', '9XO2'));
      req.flush({ status: 400, code: 'join-code-invalid' }, { status: 400, statusText: 'Bad Request' });
      await app.stable();
      expect(text(field(dialog, 'Join code').querySelector('.field__error'))).toBe(
        "That join code isn't valid. Check it and try again.",
      );
      expect(document.activeElement).toBe(control(dialog, 'Join code'));
      expect(app.router.url).toBe('/welcome');
    });

    it('asks for a code before sending anything', async () => {
      const { app, dialog } = await openJoin();
      buttonNamed(dialog, 'Join').click();
      await app.stable();
      expect(app.pending('/api/factory/join', 'POST')).toEqual([]);
      expect(text(field(dialog, 'Join code').querySelector('.field__error'))).toBe('Paste the join code.');
    });

    // L2-005 AC5, failed state
    it('asks the user to wait after too many tries', async () => {
      const { app, dialog } = await openJoin();
      (await submit(app, dialog)).flush(null, { status: 429, statusText: 'Too Many Requests' });
      await app.stable();
      expect(text(dialog.querySelector('.inline-message--danger'))).toBe(
        'Too many tries. Wait a minute before you try another join code.',
      );
    });

    // Failed state: the node does not serve the API yet (issue 039).
    it('says so honestly when this computer cannot join factories yet', async () => {
      const { app, dialog } = await openJoin();
      (await submit(app, dialog)).flush(null, { status: 404, statusText: 'Not Found' });
      await app.stable();
      expect(text(dialog.querySelector('.inline-message--danger'))).toBe(
        "This computer didn't join. This version of Tutti can't join factories yet. Nothing was changed.",
      );
    });
  });
});
