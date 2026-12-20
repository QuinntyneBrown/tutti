// Traces to: L2-005 AC4, L2-007 AC3, L2-012 AC3, L2-013, L2-009
import { buttonNamed, renderApp, type RenderedApp } from '../../testing/render-app';
import { FACTORY, peer } from '../../testing/fixtures';
import { FakeEventSource } from '../../testing/fake-event-source';

const batch = () => new Promise((r) => setTimeout(r, 60));

async function page(peers: object[] = [peer()], factory: object = FACTORY) {
  const app = await renderApp('/jobs', { factory });
  await app.node();
  await app.jobs();
  await app.peers(peers);
  return app;
}

async function peersChange(app: RenderedApp, peers: object[]) {
  FakeEventSource.last.changed('peers');
  await batch();
  await app.peers(peers);
}

const banners = (app: RenderedApp) =>
  [...app.el.querySelectorAll('app-mesh-banners tutti-banner')].map((b) => ({
    tone: [...b.classList].find((c) => c.startsWith('banner--'))?.slice('banner--'.length),
    text: b.querySelector('.banner__text')?.textContent?.replace(/\s+/g, ' ').trim(),
    action: b.querySelector('.banner__action')?.textContent?.trim(),
  }));

describe('Mesh banners', () => {
  afterEach(() => document.body.replaceChildren());

  it('shows nothing while the factory is in sync', async () => {
    const app = await page();
    expect(banners(app)).toEqual([]);
  });

  // L2-009: every peer went quiet; jobs keep running here.
  it('says when it lost contact with the other computers, and when it is back in sync', async () => {
    const app = await page();
    await peersChange(app, [peer({ status: 'offline' })]);
    expect(banners(app)).toEqual([
      { tone: 'warning', text: 'Lost contact with the other computers in Studio. Looking for them on the network; jobs keep running here.', action: undefined },
    ]);
    expect(app.el.querySelector('app-mesh-banners tutti-banner')?.getAttribute('role')).toBe('alert');

    await peersChange(app, [peer()]);
    expect(banners(app)).toEqual([{ tone: 'success', text: 'Back in sync with 1 computer.', action: undefined }]);
  });

  // L2-012 AC3: a peer whose clock is too far off is named.
  it('warns about a peer whose clock is off', async () => {
    const app = await page([peer({ clockSkew: true })]);
    expect(banners(app)).toEqual([
      { tone: 'warning', text: "Kofi's ThinkPad's clock is more than 2 minutes off this computer's. Its messages are ignored until the clocks agree.", action: undefined },
    ]);
  });

  // L2-013: an incompatible peer and what to do about it.
  it('names a peer on an incompatible version', async () => {
    const app = await page([peer(), peer({ nodeId: '33333333-3333-4333-8333-333333333333', name: "Lena's MacBook Air", status: 'incompatible', protocolVersion: 2 })]);
    expect(banners(app)).toEqual([
      { tone: 'warning', text: "Lena's MacBook Air runs an incompatible version of Tutti (protocol 2). Update Tutti on that computer to bring it back.", action: undefined },
    ]);
  });

  // L2-007 AC3: this computer missed a rotation; joining again fixes it.
  it('asks for a new join code when the secret changed, and opens the join dialog', async () => {
    const app = await page([], { ...FACTORY, status: 'secret-changed' });
    expect(banners(app)).toEqual([
      { tone: 'danger', text: 'Factory secret changed - enter a new join code to rejoin Studio.', action: 'Enter join code' },
    ]);
    buttonNamed(app.el.querySelector('app-mesh-banners')!, 'Enter join code').click();
    await app.stable();
    await batch();
    await app.stable();
    expect(app.router.url).toBe('/welcome?join=1');
    expect(app.el.querySelector('app-join-factory-dialog [role="dialog"]')).not.toBeNull();
  });

  // L2-007: another member rotated the secret; offline computers need the new code.
  it('says when the factory secret was rotated, with a way to the new join code', async () => {
    const app = await page();
    FakeEventSource.last.changed('factory');
    await batch();
    app.pending('/api/factory').forEach((r) => r.flush({ ...FACTORY, factoryId: 'ffeeddccbbaa99887766554433221100', status: 'member' }));
    await app.stable();
    expect(banners(app)).toEqual([
      { tone: 'info', text: 'The factory secret was rotated. Computers that were offline will need the new join code.', action: 'Show join code' },
    ]);
    buttonNamed(app.el.querySelector('app-mesh-banners')!, 'Show join code').click();
    await app.stable();
    expect(app.router.url).toBe('/settings');
  });

  // L2-005 AC4 / L2-010: no usable network, so the computer works on its own.
  it('shows the offline state when this computer has no usable network', async () => {
    const app = await page([]);
    app.pending('/api/health').forEach((r) => r.flush({ status: 'degraded', mesh: { status: 'degraded', mode: 'isolated', interfaces: [], onlinePeers: 0 } }));
    await app.stable();
    expect(app.el.querySelector('.network-ring__readout')?.textContent?.trim()).toBe('Working on its own');
    expect(app.text('app-computers-panel .computers-panel__note')).toBe(
      "This computer has no usable network, so it's working on its own. It keeps running the jobs queued here and shares them when it's back on the network.",
    );
  });
});
