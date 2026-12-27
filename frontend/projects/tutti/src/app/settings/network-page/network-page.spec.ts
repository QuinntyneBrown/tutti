// Traces to: L2-304 (Tablets has its place), L2-076 (AC2, AC7: the Network section), L2-077 (AC1, AC4: Certificate and Trust the certificate), L2-059 (the Settings page's sections)
import { buttonNamed, renderApp, type RenderedApp } from '../../testing/render-app';
import { text } from '../../testing/dom';

const unavailable = { status: 503, statusText: 'Service Unavailable' };
const FINGERPRINT = '4F:A2:91:0C:7E:D3:58:B6:21:9A:E0:44:C7:1F:83:6D:2B:95:E8:0A:73:CC:16:D9:5F:38:A4:E2:0B:67:C1:9D';
const CERTIFICATE = { name: 'Tutti Local CA (quinn)', file: 'tutti-ca.crt', validUntil: '2028-12-19T12:00:00Z', fingerprint: FINGERPRINT };
const NETWORK = { hostname: 'quinns-mac.local', address: '192.168.1.24', port: 7443, wifi: 'Harbour Labs 5G', homeNetwork: false, certificate: CERTIFICATE };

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
    expect(sections).toEqual(['Address', 'Who can connect', 'Tablets', 'Certificate', 'Trust the certificate']);
    expect(app.el.querySelector('.settings-layout__description')).toBeNull();
    expect(app.el.querySelectorAll('section[tutti-settings-section]')[3].querySelector('.settings-section__hint')).toBeNull();
    expect(app.text('.certificate__advice')).toContain('fingerprint');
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

  describe('Certificate and Trust the certificate (L2-077)', () => {
    const certificatePart = (app: RenderedApp) => app.el.querySelector('section[aria-labelledby] .certificate')!;
    const facts = (app: RenderedApp) =>
      Object.fromEntries(
        [...certificatePart(app).querySelectorAll('dl div[tutti-fact], dl > div')].map((row) => [text(row.querySelector('dt')), text(row.querySelector('dd'))]),
      );
    const tablist = (app: RenderedApp, name: string) => app.el.querySelector<HTMLElement>(`[role="tablist"][aria-label="${name}"]`)!;
    const tab = (app: RenderedApp, list: string, name: string) =>
      [...tablist(app, list).querySelectorAll<HTMLButtonElement>('[role="tab"]')].find((t) => text(t) === name)!;
    const panelOf = (app: RenderedApp, list: string) => {
      const selected = tablist(app, list).querySelector('[aria-selected="true"]')!;
      return app.el.querySelector<HTMLElement>(`[role="tabpanel"][aria-labelledby="${selected.id}"]`)!;
    };
    const press = async (app: RenderedApp, target: HTMLElement, key: string) => {
      target.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }));
      await app.stable();
    };

    // L2-077 AC1
    it("shows the authority's name, file, expiry and fingerprint, with Copy fingerprint and Download certificate", async () => {
      const app = await network();
      const shown = facts(app);
      expect(shown['Name']).toBe('Tutti Local CA (quinn) · quinns-mac.local');
      expect(shown['File']).toBe('tutti-ca.crt');
      expect(shown['Valid until']).toBe('19 December 2028');
      expect(shown['SHA-256']).toContain(FINGERPRINT);
      expect(buttonNamed(certificatePart(app), 'Copy fingerprint')).toBeTruthy();
      const download = [...certificatePart(app).querySelectorAll<HTMLAnchorElement>('a')].find((a) => text(a) === 'Download certificate')!;
      expect(download.getAttribute('href')).toBe('/api/node/network/certificate');
      expect(download.getAttribute('download')).toBe('tutti-ca.crt');
      expect(text(certificatePart(app))).toContain('Before you trust it on a device, check the fingerprint matches the one shown here.');
    });

    it('says to run the installer when this computer has no certificate authority, and shows no steps', async () => {
      const app = await network({ ...NETWORK, certificate: null });
      expect(text(app.el.querySelector('section tutti-inline-message'))).toContain("Tutti's certificate authority isn't on this computer. Run the installer again to make one.");
      expect(app.el.querySelector('[role="tablist"]')).toBeNull();
      const sections = [...app.el.querySelectorAll('section[tutti-settings-section] h2')].map((h) => text(h));
      expect(sections).toEqual(['Address', 'Who can connect', 'Tablets', 'Certificate']);
    });

    // L2-077 AC4: numbered device steps that give the download address.
    it('shows numbered steps for Android, iPhone and iPad, and Computers, with the download address', async () => {
      const app = await network();
      const devices = [...tablist(app, 'Device').querySelectorAll('[role="tab"]')].map((t) => text(t));
      expect(devices).toEqual(['Android', 'iPhone and iPad', 'Computers']);

      const android = [...panelOf(app, 'Device').querySelectorAll('ol li')].map((li) => text(li));
      expect(android.length).toBe(4);
      expect(android[0]).toContain('http://quinns-mac.local/tutti-ca.crt');
      expect(android[3]).toContain('It shows as “Tutti Local CA (quinn)”');

      tab(app, 'Device', 'iPhone and iPad').click();
      await app.stable();
      const ios = [...panelOf(app, 'Device').querySelectorAll('ol li')].map((li) => text(li));
      expect(ios.length).toBe(3);
      expect(ios[0]).toContain('http://quinns-mac.local/tutti-ca.crt');
      expect(ios[2]).toContain('Settings → General → About → Certificate Trust Settings');
      expect(ios[2]).toContain('turn on “Tutti Local CA (quinn)”');
      expect(text(panelOf(app, 'Device'))).toContain("Step 3 is easy to miss. Without it, the web app won't connect.");

      tab(app, 'Device', 'Computers').click();
      await app.stable();
      const platforms = [...panelOf(app, 'Device').querySelectorAll('.trust__platform-name')].map((p) => text(p));
      expect(platforms).toEqual(['Mac', 'Windows', 'Linux', 'Firefox']);
      expect(buttonNamed(panelOf(app, 'Device'), 'Copy Linux commands')).toBeTruthy();
    });

    // L2-077 AC4: each command names tutti-ca.crt, calls /api/jobs and has Copy.
    it('shows a command to copy for curl, Node and Python, each trusting tutti-ca.crt and calling /api/jobs', async () => {
      const app = await network();
      const commands: Record<string, string> = { curl: 'Copy curl command', Node: 'Copy Node command', Python: 'Copy Python code' };
      for (const [name, copy] of Object.entries(commands)) {
        tab(app, 'Command-line client', name).click();
        await app.stable();
        const panel = panelOf(app, 'Command-line client');
        const code = panel.querySelector('pre')!.textContent!;
        expect(code).toContain('tutti-ca.crt');
        expect(code).toContain('https://quinns-mac.local:7443/api/jobs');
        expect(code).toContain('TUTTI_TOKEN');
        expect(buttonNamed(panel, copy)).toBeTruthy();
      }
      expect(panelOf(app, 'Command-line client').querySelector('pre')!.textContent).toContain('verify="tutti-ca.crt"');
      expect(text(app.el.querySelector('.trust'))).toContain("Don't turn certificate checks off.");
    });

    // L2-077 AC6: the tabs work with the arrow keys.
    it('moves between tabs with the arrow keys, Home and End', async () => {
      const app = await network();
      const android = tab(app, 'Device', 'Android');
      android.focus();
      await press(app, android, 'ArrowRight');
      expect(tab(app, 'Device', 'iPhone and iPad').getAttribute('aria-selected')).toBe('true');
      expect(document.activeElement).toBe(tab(app, 'Device', 'iPhone and iPad'));
      await press(app, tab(app, 'Device', 'iPhone and iPad'), 'End');
      expect(tab(app, 'Device', 'Computers').getAttribute('aria-selected')).toBe('true');
      await press(app, tab(app, 'Device', 'Computers'), 'ArrowRight');
      expect(tab(app, 'Device', 'Android').getAttribute('aria-selected')).toBe('true');
      expect(tab(app, 'Command-line client', 'curl').getAttribute('aria-selected')).toBe('true');
    });

    it('asks to turn on Home network first while it is off, so a device can download the certificate', async () => {
      const app = await network();
      expect(text(app.el.querySelector('.trust__lead'))).toBe('For web apps opened in a browser. Turn on Home network first, so the device can download the certificate.');
    });

    it('drops that advice while home network access is on', async () => {
      const app = await network({ ...NETWORK, homeNetwork: true });
      expect(text(app.el.querySelector('.trust__lead'))).toBe('For web apps opened in a browser.');
    });
  });
});
