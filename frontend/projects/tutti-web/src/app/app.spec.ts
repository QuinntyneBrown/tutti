// Traces to: L2-056
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { App } from './app';
import { installFakeMedia } from './testing/media';
import { EVENT_SOURCE } from './core/realtime-events';
import { FakeEventSource } from './testing/fake-event-source';

describe('App shell', () => {
  let http: HttpTestingController;

  beforeEach(async () => {
    localStorage.clear();
    installFakeMedia(false);
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: EVENT_SOURCE, useValue: (url: string) => new FakeEventSource(url) }],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
  });

  function render() {
    const fixture = TestBed.createComponent(App);
    fixture.autoDetectChanges();
    document.body.appendChild(fixture.nativeElement);
    return fixture;
  }

  async function ready() {
    const fixture = render();
    http.expectOne('/api/node').flush({ nodeId: 'n1', name: "Ada's MacBook Pro", agents: [] });
    http.match((r) => r.url === '/api/jobs').forEach((r) => r.flush({ items: [], total: 0, nextCursor: null }));
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  afterEach(() => document.body.replaceChildren());

  it('renders the brand, the top bar and the three regions', async () => {
    const el = await ready();
    expect(el.querySelector('header .topbar__brand')?.getAttribute('aria-label')).toBe('Tutti home');
    expect(el.querySelector('h1')?.textContent?.trim()).toBe("Ada's MacBook Pro");
    const regions = [...el.querySelectorAll('main section h2')].map((h) => h.textContent?.trim());
    expect(regions).toEqual(['Computers', 'Jobs', 'Activity']);
    expect(el.querySelector('main')?.getAttribute('aria-busy')).toBe('false');
  });

  // L2-056 AC2: keyboard users can skip straight to the content.
  it('moves focus to main when the skip link is activated', async () => {
    const el = await ready();
    const skip = el.querySelector<HTMLAnchorElement>('a.skip-link')!;
    expect(el.querySelector('a, button')).toBe(skip);
    skip.click();
    expect(document.activeElement).toBe(el.querySelector('main#main'));
  });

  it('shows the loading state until the node answers', async () => {
    const fixture = render();
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('main')?.getAttribute('aria-busy')).toBe('true');
    expect(el.querySelectorAll('.skeleton').length).toBeGreaterThan(0);
    http.expectOne('/api/node').flush({ nodeId: 'n1', name: 'Ada', agents: [] });
  });

  it('shows the error state and retries', async () => {
    const fixture = render();
    http.expectOne('/api/node').flush(null, { status: 503, statusText: 'Unavailable' });
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('[role="alert"]')?.textContent).toContain("Couldn't load the factory");

    el.querySelector<HTMLButtonElement>('[role="alert"] button')!.click();
    http.expectOne('/api/node').flush({ nodeId: 'n1', name: 'Ada', agents: [] });
    await fixture.whenStable();
    expect(el.querySelector('[role="alert"]')).toBeNull();
  });

  it('switches theme from the top bar', async () => {
    const el = await ready();
    const toggle = el.querySelector<HTMLButtonElement>('button[aria-label="Switch to dark theme"]')!;
    toggle.click();
    TestBed.tick();
    expect(document.documentElement.dataset['theme']).toBe('dark');
    expect(el.querySelector('button[aria-label="Switch to light theme"]')).not.toBeNull();
  });

  // L2-037: New job opens the dialog, and closing it returns focus to the button.
  it('opens the New job dialog from the top bar and returns focus on close', async () => {
    const el = await ready();
    const button = [...el.querySelectorAll<HTMLButtonElement>('.topbar button')].find((b) => b.textContent?.includes('New job'))!;
    button.focus();
    button.click();
    TestBed.tick();
    await new Promise((r) => setTimeout(r));
    TestBed.tick();
    const dialog = el.querySelector('[role="dialog"]');
    expect(dialog?.getAttribute('aria-labelledby')).toBe('new-job-title');
    el.querySelector<HTMLButtonElement>('.dialog__footer .btn:not(.btn--primary)')!.click();
    TestBed.tick();
    expect(el.querySelector('[role="dialog"]')).toBeNull();
    expect(document.activeElement).toBe(button);
    expect(el.querySelector('.toast-region[aria-live="polite"]')).not.toBeNull();
  });

  // L2-038: the drawer opens from ?job=<id>, so a job can be linked to, and closing clears it.
  it('opens the job drawer from the URL and from in-app job links', async () => {
    history.replaceState(null, '', '/?job=j-9');
    const el = await ready();
    await new Promise((r) => setTimeout(r));
    TestBed.tick();
    http.expectOne('/api/jobs/j-9').flush({ title: 'Job not found' }, { status: 404, statusText: 'Not Found' });
    http.match('/api/jobs/j-9/events').filter((r) => !r.cancelled).forEach((r) => r.flush(null, { status: 404, statusText: 'Not Found' }));
    TestBed.tick();
    expect(el.querySelector('.drawer__title')?.textContent).toContain('Job not found');
    el.querySelector<HTMLAnchorElement>('.empty__actions a')!.click();
    TestBed.tick();
    expect(el.querySelector('.drawer')).toBeNull();
    expect(location.search).toBe('');

    const link = document.createElement('a');
    link.href = '?job=j-10';
    el.appendChild(link);
    link.click();
    TestBed.tick();
    expect(location.search).toBe('?job=j-10');
    await new Promise((r) => setTimeout(r));
    TestBed.tick();
    http.expectOne('/api/jobs/j-10');
    history.replaceState(null, '', '/');
  });
});
