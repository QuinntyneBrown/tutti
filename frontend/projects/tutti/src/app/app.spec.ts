// Traces to: L2-036, L2-055, L2-056
import { TestBed } from '@angular/core/testing';
import { ThemeService, ToastService } from '@tutti/components';
import { buttonNamed, renderApp } from './testing/render-app';
import { JOBS, job, peer } from './testing/fixtures';
import { MeshStore } from './core/mesh-store';
import { FakeEventSource } from './testing/fake-event-source';
import { LiveAnnouncer } from './core/live-announcer';

describe('App shell', () => {
  afterEach(() => {
    document.body.replaceChildren();
    document.documentElement.removeAttribute('data-theme');
    vi.useRealTimers();
  });

  // L2-036: the header shows the lockup, the factory, Settings, the theme toggle and New job.
  it('frames the factory page with the library top bar and its actions', async () => {
    const app = await renderApp('/jobs');
    await app.node();
    const header = app.el.querySelector('tutti-app-frame tutti-top-bar header.topbar')!;
    expect(header.querySelector('.topbar__brand')?.getAttribute('aria-label')).toBe('Tutti home');
    expect(app.text('h1.topbar__factory-name')).toBe('Studio');
    expect(buttonNamed(header, 'Settings for this computer')).toBeTruthy();
    expect(buttonNamed(header, 'Switch to light theme')).toBeTruthy();
    expect(buttonNamed(header, 'New job')).toBeTruthy();
    expect(app.el.querySelector('tutti-toast-region[aria-live="polite"]')).not.toBeNull();
    expect(app.el.querySelector('.app__live[aria-live="polite"]')).not.toBeNull();
  });

  // L2-036 AC8, AC9 (MP SyncPill & Wi-Fi): the multicast group, Wi-Fi name and peers in sync; isolated reads No network.
  it('shows the sync pill, Wi-Fi name and network state in the header', async () => {
    const app = await renderApp('/jobs');
    await app.node();
    const health = (mode: string, wifi?: string | null) =>
      app.pending('/api/health').forEach((r) =>
        r.flush({ status: 'healthy', mesh: { status: 'healthy', mode, interfaces: [], onlinePeers: 1, group: '239.255.77.77:47700', wifi } }),
      );
    health('connected');
    await app.stable();
    expect(app.text('tutti-top-bar tutti-sync-pill')).toBe('multicast 239.255.77.77:47700 · looking for peers…');
    await app.peers([peer(), peer({ nodeId: 'gone', status: 'offline' })]);
    expect(app.text('tutti-top-bar tutti-sync-pill')).toBe('multicast 239.255.77.77:47700 · 1 peer in sync');
    expect(app.el.querySelector('.topbar__network')).toBeNull();

    TestBed.inject(MeshStore).load();
    health('connected', 'Harbour Labs 5G');
    await app.stable();
    expect(app.text('.topbar__network')).toBe('Harbour Labs 5G');

    TestBed.inject(MeshStore).load();
    health('isolated', 'Harbour Labs 5G');
    await app.stable();
    expect(app.text('tutti-top-bar tutti-sync-pill')).toBe('isolated · jobs run here');
    expect(app.text('.topbar__network')).toBe('No network');
  });

  it('shows no sync pill on the welcome page', async () => {
    const app = await renderApp('/welcome', { factory: null });
    expect(app.el.querySelector('tutti-sync-pill')).toBeNull();
  });

  // Without a factory name the header names this computer, once it answers.
  it('shows a skeleton for the name until this computer answers', async () => {
    const app = await renderApp('/jobs', { factory: 'unavailable' });
    expect(app.el.querySelector('.topbar__factory-skeleton')).not.toBeNull();
    await app.node();
    expect(app.el.querySelector('.topbar__factory-skeleton')).toBeNull();
  });

  // L2-056 AC2: keyboard users can skip straight to the content.
  it('makes the skip link the first stop and moves focus to main', async () => {
    const app = await renderApp('/jobs');
    await app.node();
    const skip = app.el.querySelector<HTMLAnchorElement>('a.skip-link')!;
    expect(app.el.querySelector('a, button')).toBe(skip);
    skip.click();
    expect(document.activeElement).toBe(app.el.querySelector('main#main'));
  });

  // L2-056 AC6: the theme toggle overrides the OS and is remembered.
  it('switches theme from the top bar and remembers it', async () => {
    const app = await renderApp('/jobs');
    await app.node();
    buttonNamed(app.el, 'Switch to light theme').click();
    await app.stable();
    expect(document.documentElement.dataset['theme']).toBe('light');
    expect(TestBed.inject(ThemeService).theme()).toBe('light');
    expect(buttonNamed(app.el, 'Switch to dark theme')).toBeTruthy();
  });




  it('shows toasts from the ToastService in the region', async () => {
    const app = await renderApp('/jobs');
    await app.node();
    TestBed.inject(ToastService).show({ tone: 'success', title: 'Job queued', text: 'Fix it' });
    await app.stable();
    expect(app.text('tutti-toast-region .toast__title')).toBe('Job queued');
    TestBed.inject(ToastService).clear();
  });

  // L2-056 AC3: status changes are announced politely, at most once every 2 s.
  it('announces job status changes in the live region', async () => {
    const app = await renderApp('/jobs');
    await app.node();
    await app.jobs(JOBS);
    expect(app.text('.app__live')).toBe('');

    FakeEventSource.last.changed('jobs');
    await new Promise((r) => setTimeout(r, 60));
    await app.jobs(JOBS.map((j) => (j.jobId === 'c3' ? job({ ...j, status: 'Running' }) : j)));
    TestBed.inject(LiveAnnouncer).flush();
    await app.stable();
    expect(app.text('.app__live')).toBe('Fix flaky test LedgerSyncTests.Retry is running');
  });
});
