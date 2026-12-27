// Traces to: L2-304 AC3 and AC5 (a paired tablet has tablet mode only, and asks for a code once it is removed)
import { HttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { configFor } from '../app.config';
import { pairedRoutes } from '../app.routes';
import { RELOAD_PAGE } from '../core/paired-tablet';
import { RealtimeEvents } from '../core/realtime-events';
import { readDevice } from '../core/this-device';

describe('A paired tablet', () => {
  function setup(device: 'owner' | 'paired') {
    const reload = vi.fn();
    TestBed.configureTestingModule({
      providers: [...configFor(device).providers, provideHttpClientTesting(), { provide: RELOAD_PAGE, useValue: reload }],
    });
    return { reload, http: TestBed.inject(HttpTestingController) };
  }

  it('loads the page again when the node no longer knows it', () => {
    const { reload, http } = setup('paired');
    TestBed.inject(HttpClient).get('/api/jobs').subscribe({ error: () => undefined });
    http.expectOne('/api/jobs').flush(null, { status: 503, statusText: 'Unavailable' });
    expect(reload).not.toHaveBeenCalled();

    TestBed.inject(RealtimeEvents).lost.next();
    http.expectOne('/api/session').flush(null, { status: 401, statusText: 'Unauthorized' });
    expect(reload).toHaveBeenCalledTimes(1);
  });

  it('leaves the owner’s own browser as it was', () => {
    const { reload, http } = setup('owner');
    TestBed.inject(HttpClient).get('/api/jobs').subscribe({ error: () => undefined });
    http.expectOne('/api/jobs').flush(null, { status: 401, statusText: 'Unauthorized' });
    TestBed.inject(RealtimeEvents).lost.next();
    http.expectNone('/api/session');
    expect(reload).not.toHaveBeenCalled();
  });

  it('has the routes of tablet mode only', () => {
    expect(pairedRoutes.map((route) => route.path)).toEqual(['tablet', 'welcome', 'jobs/:id', 'workflows/:id', '**']);
  });

  it('is told by the page, and the owner’s when the page says nothing', () => {
    const page = (content: string) => new DOMParser().parseFromString(`<meta name="tutti-device" content="${content}">`, 'text/html');
    expect([page('paired'), page('new'), page('__TUTTI_DEVICE__')].map(readDevice)).toEqual(['paired', 'new', 'owner']);
  });
});
