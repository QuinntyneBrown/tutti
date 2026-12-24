import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { Subject } from 'rxjs';
import { FactoryStore } from '../core/factory-store';
import { JobsStore } from '../core/jobs-store';
import { NodeInfoStore } from '../core/node-info';
import { EVENT_SOURCE, RealtimeEvents } from '../core/realtime-events';
import { JobDetail } from '../jobs/job-detail/job-detail';
import { FakeEventSource } from './fake-event-source';

const NOW = Date.parse('2026-12-24T14:20:00Z');

/** The facts of a job's page, as "term: value". */
export async function jobFacts(over: Record<string, unknown>): Promise<string[]> {
  TestBed.configureTestingModule({
    imports: [JobDetail],
    providers: [
      provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
      { provide: JobsStore, useValue: { items: signal([]), state: signal('ready'), load: () => undefined } },
      { provide: FactoryStore, useValue: { factory: signal({ name: 'Studio' }) } },
      { provide: NodeInfoStore, useValue: { node: signal({ nodeId: 'here', name: 'Studio Mac' }) } },
      { provide: RealtimeEvents, useValue: { changes: new Subject<ReadonlySet<string>>() } },
      { provide: EVENT_SOURCE, useValue: (u: string) => new FakeEventSource(u) },
    ],
  });
  const fixture = TestBed.createComponent(JobDetail);
  fixture.componentRef.setInput('id', 'j1');
  fixture.autoDetectChanges();
  await fixture.whenStable();
  const http = TestBed.inject(HttpTestingController);
  http.expectOne('/api/jobs/j1').flush({
    jobId: 'j1', status: 'Queued', createdBy: 'here', attemptCount: 1, cancelRequested: false,
    createdAt: new Date(NOW - 300_000).toISOString(),
    draft: { kind: 'implement', title: 'Export', prompt: 'Export', priority: 'normal', requiredCapabilities: [], dependsOn: [], maxAttempts: 3 },
    ...over,
  });
  http.expectOne('/api/jobs/j1/events').flush([]);
  await fixture.whenStable();
  const el = fixture.nativeElement as HTMLElement;
  const text = (e: Element | null) => e!.textContent!.replace(/\s+/g, ' ').trim();
  return [...el.querySelectorAll('dt')].map((dt) => `${text(dt)}: ${text(dt.nextElementSibling)}`);
}
