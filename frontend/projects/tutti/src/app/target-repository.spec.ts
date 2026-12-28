// Traces to: L2-308, L2-038
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { signal } from '@angular/core';
import { Subject } from 'rxjs';
import { JobDetail } from './jobs/job-detail/job-detail';
import { FactoryStore } from './core/factory-store';
import { JobsStore } from './core/jobs-store';
import { NodeInfoStore } from './core/node-info';
import { EVENT_SOURCE, RealtimeEvents } from './core/realtime-events';

const ID = 'aaaaaaaa-0000-0000-0000-000000000001';

describe('Target repository on the job page', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [JobDetail],
      providers: [
        provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
        { provide: JobsStore, useValue: { items: signal([]), state: signal('ready'), load: vi.fn() } },
        { provide: FactoryStore, useValue: { factory: signal({ name: 'Studio' }) } },
        { provide: NodeInfoStore, useValue: { node: signal({ nodeId: 'here', name: 'M5' }) } },
        { provide: RealtimeEvents, useValue: { changes: new Subject() } },
        { provide: EVENT_SOURCE, useValue: () => ({ addEventListener: vi.fn(), close: vi.fn() }) },
      ],
    });
  });
  afterEach(() => document.body.replaceChildren());

  /** The Repository fact of a queued job with this repository field and target, or null when the page has none. */
  async function repositoryFact(repository: { url: string; ref?: string } | null, targetRepository?: string) {
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(JobDetail);
    document.body.appendChild(fixture.nativeElement);
    fixture.componentRef.setInput('id', ID);
    fixture.autoDetectChanges();
    await fixture.whenStable();
    http.expectOne(`/api/jobs/${ID}`).flush({
      jobId: ID, status: 'Queued', createdBy: 'here', attemptCount: 0, cancelRequested: false,
      createdAt: new Date().toISOString(), targetRepository,
      draft: {
        kind: 'design', title: 'Refresh the README', prompt: 'Work in C:\\projects\\tutti-bot', priority: 'normal',
        repository, requiredCapabilities: [], dependsOn: [], maxAttempts: 3, pushBranch: false,
      },
    });
    http.expectOne(`/api/jobs/${ID}/events`).flush([]);
    await fixture.whenStable();
    const term = [...(fixture.nativeElement as HTMLElement).querySelectorAll('dt')].find((dt) => dt.textContent?.trim() === 'Repository');
    const value = term?.nextElementSibling as HTMLElement | undefined;
    if (!value) return null;
    const link = value.querySelector('a');
    return {
      text: value.textContent!.replace(/\s+/g, ' ').trim(),
      href: link?.getAttribute('href') ?? null,
      link: link?.textContent?.trim() ?? null,
      target: link?.getAttribute('target') ?? null,
      rel: link?.getAttribute('rel') ?? null,
      html: value.innerHTML,
    };
  }

  // AC1
  it('links the target to GitHub in a new tab, with the ref of the repository field', async () => {
    const fact = await repositoryFact({ url: 'git@github.com:acme/ledger.git', ref: 'main' }, 'acme/ledger');
    expect(fact).toMatchObject({
      text: 'acme/ledger @ main', link: 'acme/ledger', href: 'https://github.com/acme/ledger',
      target: '_blank', rel: 'noopener noreferrer',
    });
  });

  // AC1
  it('says default branch when the field has no ref', async () => {
    expect((await repositoryFact({ url: 'https://github.com/acme/ledger' }, 'acme/ledger'))?.text).toBe('acme/ledger @ default branch');
  });

  // AC3
  it('shows the target the prompt names, with no branch', async () => {
    expect(await repositoryFact(null, 'acme/tutti-bot')).toMatchObject({
      text: 'acme/tutti-bot', href: 'https://github.com/acme/tutti-bot',
    });
  });

  // AC5
  it('shows no fact when there is no target', async () => {
    expect(await repositoryFact(null)).toBeNull();
  });

  // AC2
  it('does not link a repository on another host', async () => {
    expect(await repositoryFact({ url: 'https://gitlab.com/acme/ledger.git', ref: 'main' })).toMatchObject({
      text: 'acme/ledger @ main', href: null,
    });
  });

  // AC7
  it.each([
    ['https://user:ghp_secret@github.com/acme/ledger.git', 'acme/ledger'],
    ['https://ghp_secret@gitlab.com/acme/ledger.git', undefined],
    ['https://user:ghp_secret@gitlab.com', undefined],
  ])('never shows the credentials in %s', async (url, targetRepository) => {
    const fact = await repositoryFact({ url }, targetRepository);
    expect(fact!.html).not.toContain('ghp_secret');
  });
});
