// Traces to: L2-076 (AC2, AC7: the Network section), L2-059 (the Settings page's sections)
import { buttonNamed, renderApp, type RenderedApp } from '../../testing/render-app';
import { text } from '../../testing/dom';

const unavailable = { status: 503, statusText: 'Service Unavailable' };
const NETWORK = { hostname: 'quinns-mac.local', address: '192.168.1.24', port: 7443, wifi: 'Harbour Labs 5G', homeNetwork: false };

/** /settings/network for a member of Studio, with the network settings answered (null: the node didn't answer). */
async function network(body: object | null = NETWORK) {
  const app = await renderApp('/settings/network');
  await app.node();
  answer(app, body);
  await app.stable();
  return app;
}

function answer(app: RenderedApp, body: object | null) {
  app.pending('/api/node/network').forEach((r) => (body ? r.flush(body) : r.flush(null, unavailable)));
}

const homeRow = (app: RenderedApp) => app.el.querySelector('li.access-list__item:not(.access-list__item--fixed)')!;
const toggle = (app: RenderedApp) => app.el.querySelector<HTMLButtonElement>('[role="switch"]')!;
const status = (app: RenderedApp) => text(homeRow(app).querySelector('[aria-live="polite"]'));

describe('Network settings page', () => {
  afterEach(() => document.body.replaceChildren());

  // L2-059: Network is the Settings page's second section.
  it('opens from the Network section link, at its own address', async () => {
    const app = await renderApp('/settings/clients');
    await app.node();
    app.pending('/api/client-tokens').forEach((r) => r.flush([]));
    await app.stable();
    const link = [...app.el.querySelectorAll<HTMLAnchorElement>('a')].find((a) => a.getAttribute('href') === '/settings/network')!;
    link.click();
    await app.stable();
    expect(app.router.url).toBe('/settings/network');
    expect(document.title).toBe('Network · Settings · Tutti');
    expect(text(app.el.querySelector('h1#settings-title'))).toBe('Network');
    answer(app, NETWORK);
  });

  // L2-076 AC7: the address with Copy address, and the fallback with the Mac's IP address.
  it('shows the address client programs use, with Copy address and the IP fallback', async () => {
    const app = await network();
    expect(text(app.el.querySelector('tutti-address-field code'))).toBe('https://quinns-mac.local:7443');
    expect(buttonNamed(app.el, 'Copy address')).toBeTruthy();
    expect(text(app.el.querySelector('.network__fallback'))).toBe(
      "If a device can't find quinns-mac.local, use 192.168.1.24:7443 instead. That number can change when the router restarts.",
    );
    const sections = [...app.el.querySelectorAll('section[tutti-settings-section] h2')].map((h) => text(h));
    expect(sections).toEqual(['Address', 'Who can connect']);
  });

  // L2-076 AC2: off until the owner turns it on; the Internet is always refused.
  it('reads "Only programs on this computer can send jobs" while home network access is off, and the Internet is refused', async () => {
    const app = await network();
    expect(toggle(app).getAttribute('aria-checked')).toBe('false');
    expect(toggle(app).getAttribute('aria-label')).toBe('Home-network access');
    expect(text(homeRow(app).querySelector('.access-list__description'))).toBe('Only programs on this computer can send jobs. Other devices are refused.');
    const internet = app.el.querySelector('li.access-list__item--fixed')!;
    expect(text(internet.querySelector('.access-list__heading'))).toBe('Internet');
    expect(text(internet.querySelector('.access-list__answer'))).toBe('Refused');
    expect(internet.querySelector('[role="switch"]')).toBeNull();
  });

  // L2-076 AC7: Turning on…, then Saved.
  it('turns home network access on: "Turning on…", then "Saved. Home-network access is on."', async () => {
    const app = await network();
    toggle(app).click();
    await app.stable();

    expect(toggle(app).getAttribute('aria-checked')).toBe('true');
    expect(status(app)).toBe('Turning on…');
    expect(homeRow(app).querySelector('.access-list__control')?.getAttribute('aria-busy')).toBe('true');
    const put = app.pending('/api/node/network', 'PUT');
    expect(put.length).toBe(1);
    expect(put[0].request.body).toEqual({ homeNetwork: true });

    toggle(app).click(); // ignored while saving: no second request
    expect(app.pending('/api/node/network', 'PUT').length).toBe(0);

    put[0].flush({ ...NETWORK, homeNetwork: true });
    await app.stable();
    expect(status(app)).toBe('Saved. Home-network access is on.');
    expect(text(homeRow(app).querySelector('.access-list__description'))).toBe('Phones, tablets and computers on Harbour Labs 5G can send jobs.');
  });

  it('turns it off again: "Turning off…", then "Saved. Home-network access is off."', async () => {
    const app = await network({ ...NETWORK, homeNetwork: true });
    toggle(app).click();
    await app.stable();
    expect(status(app)).toBe('Turning off…');
    app.pending('/api/node/network', 'PUT')[0].flush(NETWORK);
    await app.stable();
    expect(status(app)).toBe('Saved. Home-network access is off.');
    expect(toggle(app).getAttribute('aria-checked')).toBe('false');
  });

  it('when saving fails the switch goes back and a toast says so', async () => {
    const app = await network();
    toggle(app).click();
    await app.stable();
    app.pending('/api/node/network', 'PUT')[0].flush(null, unavailable);
    await app.stable();
    expect(toggle(app).getAttribute('aria-checked')).toBe('false');
    expect(status(app)).toBe('');
    expect(text(document.body.querySelector('tutti-toast-region'))).toContain("Home-network access wasn't turned on");
  });

  // L2-076 AC7: "on your home network" when the Wi-Fi's name is not known.
  it('says "on your home network" when the Wi-Fi has no known name', async () => {
    const app = await network({ ...NETWORK, wifi: undefined, homeNetwork: true });
    expect(text(homeRow(app).querySelector('.access-list__description'))).toBe('Phones, tablets and computers on your home network can send jobs.');
  });

  // L2-076 AC7: no network, no address.
  it('reads "No address yet" without a network, with no fallback', async () => {
    const app = await network({ ...NETWORK, address: undefined, wifi: undefined });
    expect(text(app.el.querySelector('.address-field__empty-title'))).toBe('No address yet');
    expect(app.el.querySelector('.network__fallback')).toBeNull();
    expect(app.el.querySelector('tutti-address-field button')).toBeNull();
  });

  it('uses the IP address when the network name is not known', async () => {
    const app = await network({ ...NETWORK, hostname: undefined });
    expect(text(app.el.querySelector('tutti-address-field code'))).toBe('https://192.168.1.24:7443');
    expect(app.el.querySelector('.network__fallback')).toBeNull();
  });

  it('shows skeletons while loading, and an error with Try again when the node does not answer', async () => {
    const app = await renderApp('/settings/network');
    await app.node();
    await app.stable();
    expect(app.el.querySelector('[aria-label="Loading network settings"]')?.getAttribute('aria-busy')).toBe('true');

    answer(app, null);
    await app.stable();
    expect(text(app.el.querySelector('tutti-inline-message'))).toContain("Couldn't read this computer's network settings.");
    buttonNamed(app.el, 'Try again').click();
    await app.stable();
    answer(app, NETWORK);
    await app.stable();
    expect(text(app.el.querySelector('tutti-address-field code'))).toBe('https://quinns-mac.local:7443');
  });
});
