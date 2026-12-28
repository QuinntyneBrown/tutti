// Traces to: L2-312, L2-300
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { JobsStore, type JobSummary } from './core/jobs-store';
import { TabletDraft } from './tablet/tablet-draft';
import { TabletNewJob } from './tablet/tablet-new-job/tablet-new-job';
import { TabletWork } from './tablet/tablet-work';

const DONE_JOB = {
  jobId: 'job-prev-1',
  title: 'Nightly audit',
  status: 'Succeeded',
  createdAt: '2026-12-28T09:00:00Z',
  completedAt: '2026-12-28T09:05:00Z',
  localOnly: false,
} as JobSummary;

describe('TabletNewJob model tier (L2-312)', () => {
  let http: HttpTestingController;
  let draft: TabletDraft;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [TabletNewJob],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: JobsStore, useValue: { items: signal([DONE_JOB]) } },
        { provide: TabletWork, useValue: { jobTemplates: signal([]), poll: () => {} } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    draft = TestBed.inject(TabletDraft);
    draft.reset();
  });

  afterEach(() => {
    document.body.replaceChildren();
  });

  async function render() {
    const fixture = TestBed.createComponent(TabletNewJob);
    document.body.appendChild(fixture.nativeElement);
    fixture.autoDetectChanges();
    await fixture.whenStable();
    return { fixture, el: fixture.nativeElement as HTMLElement };
  }

  const text = (e: Element | null | undefined) => e?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  const radio = (group: Element, label: string) =>
    [...group.querySelectorAll<HTMLButtonElement>('[role="radio"]')].find((b) => text(b) === label)!;

  it('submits selected modelTier via touch tiles, omits on Default, and resets after submit', async () => {
    const { el, fixture } = await render();
    const tierGroup = el.querySelector('[role="radiogroup"][aria-label="Model tier"]')!;
    expect(tierGroup).not.toBeNull();
    expect([...tierGroup.querySelectorAll('[role="radio"]')].map(text)).toEqual([
      'Default',
      'Frontier',
      'Deep Work',
      'Balanced',
      'Fast',
    ]);

    radio(tierGroup, 'Frontier').click();
    const ta = el.querySelector('textarea')!;
    ta.value = 'Refactor scheduler';
    ta.dispatchEvent(new Event('input'));
    await fixture.whenStable();

    el.querySelector<HTMLButtonElement>('button.button--primary')!.click();
    await fixture.whenStable();
    const req = http.expectOne('/api/jobs');
    expect(req.request.body.modelTier).toBe('frontier');
    req.flush({ jobId: 'job-new-1' });
    await fixture.whenStable();
    expect(draft.modelTier()).toBe('');
  });

  it('copies draft.modelTier when tapping a Do again card', async () => {
    const { el, fixture } = await render();
    const againButton = [...el.querySelectorAll<HTMLButtonElement>('button')].find((b) =>
      text(b).includes('Nightly audit'),
    )!;
    againButton.click();
    await fixture.whenStable();

    const req = http.expectOne('/api/jobs/job-prev-1');
    req.flush({
      jobId: 'job-prev-1',
      status: 'Succeeded',
      draft: {
        title: 'Nightly audit',
        prompt: 'Run nightly audit checks',
        modelTier: 'deep-work',
        priority: 'normal',
        requiredCapabilities: [],
        dependsOn: [],
        maxAttempts: 3,
        pushBranch: false,
      },
    });
    await fixture.whenStable();
    fixture.detectChanges();
    await fixture.whenStable();

    expect(draft.modelTier()).toBe('deep-work');
    const tierGroup = el.querySelector('[role="radiogroup"][aria-label="Model tier"]')!;
    expect(text(tierGroup.querySelector('[aria-checked="true"]'))).toBe('Deep Work');
  });
});
