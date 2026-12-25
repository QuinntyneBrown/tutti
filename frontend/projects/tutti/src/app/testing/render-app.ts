import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { provideRouter, Router, withComponentInputBinding } from '@angular/router';
import { App } from '../app';
import { routes } from '../app.routes';
import { EVENT_SOURCE } from '../core/realtime-events';
import type { JobStatus, JobSummary } from '../core/jobs-store';
import type { JobDetail } from '../core/job-detail-store';
import { FakeEventSource } from './fake-event-source';
import { installFakeMedia } from './media';
import { FACTORY, JOBS, NODE } from './fixtures';

const DONE = new Set<JobStatus>(['Succeeded', 'Failed', 'Cancelled']);

export interface RenderOptions {
  /**
   * The answer to GET /api/factory: a factory (Studio by default), null for 404 ("in no factory"),
   * or `unavailable` for a 503.
   */
  factory?: object | null | 'unavailable';
}

/** Lets the router's guards make their requests. */
const tick = () => new Promise((r) => setTimeout(r));

/**
 * Renders the whole app at a URL with the real routes and stores, a fake API
 * (HttpTestingController) and a fake event stream, and returns helpers that
 * answer the requests the page makes.
 */
export async function renderApp(url: string, options: RenderOptions = {}) {
  localStorage.clear();
  installFakeMedia(true);
  FakeEventSource.instances = [];
  TestBed.configureTestingModule({
    providers: [
      provideRouter(routes, withComponentInputBinding()),
      provideHttpClient(),
      provideHttpClientTesting(),
      { provide: EVENT_SOURCE, useValue: (u: string) => new FakeEventSource(u) },
    ],
  });
  const fixture = TestBed.createComponent(App);
  fixture.autoDetectChanges();
  document.body.appendChild(fixture.nativeElement);
  const http = TestBed.inject(HttpTestingController);
  const router = TestBed.inject(Router);
  const navigated = router.navigateByUrl(url);
  await tick();
  const factory = options.factory === undefined ? FACTORY : options.factory;
  for (const r of http.match((r) => r.method === 'GET' && r.url === '/api/factory')) {
    if (factory === 'unavailable') r.flush(null, { status: 503, statusText: 'Unavailable' });
    else if (factory) r.flush(factory);
    else r.flush({ status: 404, title: 'Not in a factory' }, { status: 404, statusText: 'Not Found' });
  }
  await navigated;
  await tick();
  // The step editor asks what the computers offer (L2-288); the page isn't stable until it knows.
  http.match('/api/workflows/access').forEach((r) => r.flush({ folders: [], signIns: [], toolServers: [], allowed: [] }));
  await fixture.whenStable();
  const el = fixture.nativeElement as HTMLElement;

  const stable = () => fixture.whenStable();
  const pending = (path: string, method = 'GET'): TestRequest[] =>
    http.match((r) => r.method === method && r.url === path);

  return {
    fixture,
    el,
    http,
    router,
    stable,
    /** Answers GET /api/node. */
    async node(body: object = NODE) {
      pending('/api/node').forEach((r) => r.flush(body));
      await stable();
    },
    /** Answers every pending GET /api/jobs: active, done and failed (with optional node filter). */
    async jobs(items: JobSummary[] = JOBS) {
      for (const r of pending('/api/jobs')) {
        const status = r.request.params.get('status');
        const node = r.request.params.get('node');
        const scoped = node ? items.filter((j) => j.node === node) : items;
        const page =
          status === 'failed'
            ? scoped.filter((j) => j.status === 'Failed')
            : scoped.filter((j) => DONE.has(j.status) === (status === 'done'));
        r.flush({ items: page, total: page.length, nextCursor: null });
      }
      await stable();
    },
    /** Answers every pending GET /api/peers. */
    async peers(items: object[] = []) {
      pending('/api/peers').forEach((r) => r.flush(items));
      await stable();
    },
    /** Answers GET /api/jobs/{id}, its events and its output. */
    async detail(job: JobDetail, events: object[] = [], output: string[] = []) {
      pending(`/api/jobs/${job.jobId}`).forEach((r) => r.flush(job));
      pending(`/api/jobs/${job.jobId}/events`).forEach((r) => r.flush(events));
      await stable();
      const lines = output.map((text) => ({ at: job.createdAt, text }));
      FakeEventSource.instances
        .filter((s) => s.url === `/api/jobs/${job.jobId}/output` && !s.closed)
        .forEach((s) => s.emit('snapshot', JSON.stringify({ lines })));
      await stable();
    },
    pending,
    async navigate(to: string) {
      await router.navigateByUrl(to);
      await stable();
    },
    text(selector: string): string {
      return el.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
    },
    all(selector: string): string[] {
      return [...el.querySelectorAll(selector)].map((e) => e.textContent?.replace(/\s+/g, ' ').trim() ?? '');
    },
  };
}

export type RenderedApp = Awaited<ReturnType<typeof renderApp>>;

/** Clicks a button or link found by its visible text or accessible name. */
export function buttonNamed(root: ParentNode, name: string): HTMLElement {
  const found = [...root.querySelectorAll<HTMLElement>('button, a')].find(
    (b) =>
      b.getAttribute('aria-label') === name || b.textContent?.replace(/\s+/g, ' ').trim() === name,
  );
  if (!found) throw new Error(`No button named "${name}"`);
  return found;
}
