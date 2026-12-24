// Traces to: L2-036 (header: lockup, factory, Wi-Fi, sync, Settings, theme, New job),
// L2-055 AC1 (New job keeps its name when its label hides), L2-056 AC2 (named controls)
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TopBar } from './top-bar';

@Component({
  imports: [TopBar],
  templateUrl: './top-bar.spec.host.html',
})
class Host {
  readonly factoryName = signal<string | null>('Studio');
  readonly network = signal<string | null>('Harbour Labs 5G');
  readonly isolated = signal(false);
  readonly loading = signal(false);
  settingsClicks = 0;
  clientsClicks = 0;
  newJobClicks = 0;
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const bar = fixture.nativeElement.querySelector('header') as HTMLElement;
  return { fixture, host: fixture.componentInstance, bar };
}

describe('TopBar', () => {
  it('is a header landmark with the lockup linked home', async () => {
    const { bar } = await render();
    expect(bar.classList).toContain('topbar');
    const brand = bar.querySelector('a.topbar__brand') as HTMLAnchorElement;
    expect(brand.getAttribute('href')).toBe('/jobs');
    expect(brand.getAttribute('aria-label')).toBe('Tutti, factory page');
    expect(brand.querySelector('tutti-lockup')).not.toBeNull();
  });

  it('names the factory as the page h1 with its Wi-Fi network as text', async () => {
    const { bar } = await render();
    expect(bar.querySelector('.topbar__divider')?.getAttribute('aria-hidden')).toBe('true');
    expect(bar.querySelector('h1.topbar__factory-name')?.textContent?.trim()).toBe('Studio');
    expect(bar.querySelector('.topbar__sep')?.getAttribute('aria-hidden')).toBe('true');
    const icon = bar.querySelector('tutti-icon.topbar__network-icon') as HTMLElement;
    expect(icon.getAttribute('aria-hidden')).toBe('true');
    expect(icon.classList).not.toContain('topbar__network-icon--warning');
    expect(bar.querySelector('.topbar__network')?.textContent?.trim()).toBe('Harbour Labs 5G');
  });

  it('shows "No network" with a warning icon when isolated', async () => {
    const { fixture, host, bar } = await render();
    host.network.set(null);
    host.isolated.set(true);
    await fixture.whenStable();
    expect(bar.querySelector('.topbar__network')?.textContent?.trim()).toBe('No network');
    expect(bar.querySelector('.topbar__network-icon')?.classList).toContain(
      'topbar__network-icon--warning',
    );
  });

  it('shows a skeleton name while loading', async () => {
    const { fixture, host, bar } = await render();
    host.factoryName.set(null);
    host.loading.set(true);
    await fixture.whenStable();
    expect(bar.querySelector('h1 .topbar__factory-skeleton')).not.toBeNull();
  });

  it('drops the factory context on the welcome page (no name)', async () => {
    const { fixture, host, bar } = await render();
    host.factoryName.set(null);
    host.network.set(null);
    await fixture.whenStable();
    expect(bar.querySelector('.topbar__factory')).toBeNull();
    expect(bar.querySelector('.topbar__divider')).toBeNull();
  });

  it('projects the sync pill and extra actions, then Clients & network, Settings, the theme toggle and New job', async () => {
    const { bar } = await render();
    const actions = bar.querySelector('.topbar__actions') as HTMLElement;
    const order = Array.from(actions.children).map(
      (el) => el.id || el.getAttribute('aria-label') || (el.classList.contains('topbar__clients') ? 'topbar__clients' : el.tagName.toLowerCase()),
    );
    expect(order).toEqual([
      'sync',
      'help',
      'topbar__clients',
      'Settings for this computer',
      'tutti-full-screen-toggle',
      'tutti-theme-toggle',
      'button',
    ]);
  });

  it('emits settingsClick and newJobClick; New job keeps its accessible name', async () => {
    const { host, bar } = await render();
    (bar.querySelector('[aria-label="Settings for this computer"]') as HTMLButtonElement).click();
    const newJob = bar.querySelector('button.topbar__new-job') as HTMLButtonElement;
    expect(newJob.classList).toContain('button--primary');
    expect(newJob.classList).toContain('button--collapse');
    expect(newJob.querySelector('.button__label')?.textContent?.trim()).toBe('New job');
    newJob.click();
    expect(host.settingsClicks).toBe(1);
    expect(host.newJobClicks).toBe(1);
  });

  // L2-059: Clients & network opens the Settings page; its label is its name at every width.
  it('emits clientsClick from Clients & network', async () => {
    const { host, bar } = await render();
    const clients = bar.querySelector('button.topbar__clients') as HTMLButtonElement;
    expect(clients.textContent?.trim()).toBe('Clients & network');
    expect(clients.getAttribute('title')).toBe('Settings: clients and network');
    clients.click();
    expect(host.clientsClicks).toBe(1);
  });

  it('leaves out Settings and New job unless asked', async () => {
    const fixture = TestBed.createComponent(TopBar);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('.topbar__new-job')).toBeNull();
    expect(el.querySelector('.topbar__clients')).toBeNull();
    expect(el.querySelector('[aria-label="Settings for this computer"]')).toBeNull();
    expect(el.querySelector('tutti-theme-toggle')).not.toBeNull();
    expect(el.querySelector('a.topbar__brand')?.getAttribute('href')).toBe('/');
    expect(el.querySelector('a.topbar__brand')?.getAttribute('aria-label')).toBe('Tutti home');
  });
});
