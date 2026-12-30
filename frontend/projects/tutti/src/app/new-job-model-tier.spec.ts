// Traces to: L2-312, L2-037, L2-069
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { ToastService } from '@tutti/components';
import { JobDraftStore } from './core/job-draft-store';
import type { JobDetail } from './core/job-detail-store';
import { JobsStore } from './core/jobs-store';
import { NodeInfoStore, type NodeInfo } from './core/node-info';
import { PeersStore, type PeerInfo } from './core/peers-store';
import { NewJobDialog } from './jobs/new-job-dialog/new-job-dialog';

describe('NewJobDialog model tier (L2-312)', () => {
  let http: HttpTestingController;
  let selfCaps: ReturnType<typeof signal<NodeInfo | null>>;
  let peers: ReturnType<typeof signal<PeerInfo[]>>;

  beforeEach(() => {
    selfCaps = signal<NodeInfo | null>({
      nodeId: 'n-self',
      name: 'This Mac',
      capabilities: ['agent:claude', 'tier:deep-work', 'agent:claude:tier:deep-work'],
    } as NodeInfo);
    peers = signal<PeerInfo[]>([]);
    TestBed.configureTestingModule({
      imports: [NewJobDialog],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: JobsStore, useValue: { items: signal([]) } },
        { provide: NodeInfoStore, useValue: { node: selfCaps } },
        { provide: PeersStore, useValue: { peers } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    TestBed.inject(JobDraftStore).reset();
    TestBed.inject(ToastService).clear();
  });

  afterEach(() => {
    document.body.replaceChildren();
    localStorage.removeItem('tutti.manualJobTitle');
  });

  async function render(source?: JobDetail) {
    const fixture = TestBed.createComponent(NewJobDialog);
    document.body.appendChild(fixture.nativeElement);
    if (source) fixture.componentRef.setInput('source', source);
    fixture.componentRef.setInput('open', true);
    fixture.autoDetectChanges();
    await fixture.whenStable();
    return { fixture, el: fixture.nativeElement as HTMLElement };
  }

  const text = (e: Element | null | undefined) => e?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  const field = (el: HTMLElement, label: string) =>
    [...el.querySelectorAll<HTMLElement>('tutti-form-field')].find((f) =>
      text(f.querySelector('.field__label')).startsWith(label),
    )!;
  const button = (el: HTMLElement, name: string) =>
    [...el.querySelectorAll<HTMLButtonElement>('button')].find(
      (b) => text(b) === name || b.getAttribute('aria-label') === name,
    )!;
  const type = (input: HTMLInputElement | HTMLTextAreaElement, value: string) => {
    input.value = value;
    input.dispatchEvent(new Event('input'));
  };

  it('shows Model tier directly without expanding More options and sends modelTier only when chosen', async () => {
    const { el, fixture } = await render();
    const tierField = field(el, 'Model tier');
    expect(tierField).toBeTruthy();
    expect(button(el, 'More options').getAttribute('aria-expanded')).toBe('false');
    expect([...tierField.querySelectorAll('[role="radio"]')].map(text)).toEqual([
      'Default',
      'Frontier',
      'Deep Work',
      'Balanced',
      'Fast',
    ]);
    expect(text(tierField.querySelector('[aria-checked="true"]'))).toBe('Default');

    // Submit with Default omits modelTier.
    type(field(el, 'Prompt').querySelector('textarea')!, 'Run default tier');
    button(el, 'Queue job').click();
    await fixture.whenStable();
    const req1 = http.expectOne('/api/jobs');
    expect('modelTier' in req1.request.body).toBe(false);
    req1.flush({ jobId: 'j-1', status: 'Queued', deduplicated: false });
    await fixture.whenStable();

    // Reopen, pick Deep Work, submit includes modelTier: 'deep-work'.
    fixture.componentInstance.open.set(true);
    await fixture.whenStable();
    button(field(el, 'Model tier'), 'Deep Work').click();
    type(field(el, 'Prompt').querySelector('textarea')!, 'Run deep work');
    await fixture.whenStable();
    button(el, 'Queue job').click();
    await fixture.whenStable();
    const req2 = http.expectOne('/api/jobs');
    expect(req2.request.body.modelTier).toBe('deep-work');
    req2.flush({ jobId: 'j-2', status: 'Queued', deduplicated: false });
    await fixture.whenStable();
  });

  it('keeps tier selection free of provider setup warnings for local and shared jobs', async () => {
    peers.set([
      {
        nodeId: 'n-peer',
        name: 'Peer Mac',
        status: 'online',
        capabilities: ['agent:codex', 'tier:frontier', 'agent:codex:tier:frontier'],
      } as PeerInfo,
    ]);
    const { el, fixture } = await render();

    // Frontier is available on peer -> no warning.
    button(field(el, 'Model tier'), 'Frontier').click();
    await fixture.whenStable();
    expect(field(el, 'Model tier').querySelector('.field__warning')).toBeNull();

    // Switching Run on to Locally makes Frontier unavailable locally.
    button(field(el, 'Run on'), 'Locally').click();
    await fixture.whenStable();
    expect(field(el, 'Model tier').querySelector('.field__warning')).toBeNull();

    // Switching Run on to Externally checks peer capabilities.
    button(field(el, 'Run on'), 'Externally').click();
    await fixture.whenStable();
    expect(field(el, 'Model tier').querySelector('.field__warning')).toBeNull();

    // Fast is unavailable everywhere.
    button(field(el, 'Run on'), 'Default').click();
    button(field(el, 'Model tier'), 'Fast').click();
    await fixture.whenStable();
    expect(field(el, 'Model tier').querySelector('.field__warning')).toBeNull();
  });

  it('pre-fills Model tier from the source job in Create follow-up and renders 400 errors inline', async () => {
    const source = {
      jobId: 'source-1',
      status: 'Succeeded',
      draft: {
        title: 'First step',
        prompt: 'Do step 1',
        priority: 'normal',
        requiredCapabilities: [],
        dependsOn: [],
        maxAttempts: 3,
        pushBranch: true,
        modelTier: 'frontier',
      },
    } as unknown as JobDetail;

    const { el, fixture } = await render(source);
    expect(text(field(el, 'Model tier').querySelector('[aria-checked="true"]'))).toBe('Frontier');

    type(field(el, 'Prompt').querySelector('textarea')!, 'Follow up work');
    await fixture.whenStable();
    button(el, 'Queue job').click();
    await fixture.whenStable();

    const req = http.expectOne('/api/jobs');
    expect(req.request.body.modelTier).toBe('frontier');
    req.flush(
      { status: 400, errors: { modelTier: ['Unknown model tier.'] } },
      { status: 400, statusText: 'Bad Request' },
    );
    await fixture.whenStable();
    expect(text(field(el, 'Model tier').querySelector('.field__error'))).toBe('Unknown model tier.');
    expect(button(el, 'More options').getAttribute('aria-expanded')).toBe('false');
  });
});
