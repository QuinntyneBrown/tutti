// Traces to: L2-271 AC5
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { resumeTime } from '../../core/job-view';
import { WorkflowNotices, type WorkflowNotice } from './workflow-notices';

async function render(notices: WorkflowNotice[]) {
  TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  const fixture = TestBed.createComponent(WorkflowNotices);
  fixture.componentRef.setInput('runId', 'r1');
  fixture.detectChanges();
  const http = TestBed.inject(HttpTestingController);
  http.expectOne('/api/workflows/r1/notices').flush(notices);
  await fixture.whenStable();
  return { fixture, http, el: fixture.nativeElement as HTMLElement };
}

describe('WorkflowNotices', () => {
  it('names the agent that is at its limit and when it is back', async () => {
    const until = '2026-01-30T03:10:00Z';
    const { fixture, http, el } = await render([
      { kind: 'agent-limit', agent: 'claude', until, jobs: 3 },
      { kind: 'agent-signed-out', agent: 'codex', jobs: 1 },
      { kind: 'from-a-newer-node' },
    ]);
    const text = [...el.querySelectorAll('tutti-inline-message')].map((m) => m.textContent!.trim().replace(/\s+/g, ' '));
    expect(text).toEqual([
      `Claude is at its usage limit. 3 jobs wait until ${resumeTime(until)}.`,
      'Codex is signed out. 1 job waits until you sign in to it again.',
    ]);
    fixture.componentRef.setInput('revision', 2);
    fixture.detectChanges();
    http.expectOne('/api/workflows/r1/notices').flush([]);
    await fixture.whenStable();
    expect(el.querySelector('tutti-inline-message')).toBeNull();
  });

  // L2-276 AC4, L2-277 AC3
  it('lists the steps a run went without, and offers the tasks that need the owner', async () => {
    const { fixture, el } = await render([
      { kind: 'gaps', steps: ['Lint', 'Changelog'] },
      { kind: 'held', step: 'Retry 3 · Export', cause: 'repeated', text: 'No negative case', busy: true },
    ]);
    const text = [...el.querySelectorAll('tutti-inline-message')].map((m) => m.textContent!.replace(/\s+/g, ' '));
    expect(text[0]).toContain(
      'Completed with gaps. Skipped: Lint, Changelog. Later steps were told what was missing.',
    );
    expect(text[1]).toContain(
      'Retry 3 · Export needs you. Rejected twice for the same reason: No negative case. Other work continues.',
    );
    let asked = 0;
    fixture.componentInstance.review.subscribe(() => asked++);
    [...el.querySelectorAll('button')].find((b) => b.textContent!.trim() === 'Review tasks')!.click();
    expect(asked).toBe(1);
  });

  // L2-281 AC5
  it('says when an email did not go out, and sends it again', async () => {
    const { http, el } = await render([{ kind: 'email', cause: 'Failed' }]);
    expect(el.textContent).toContain('Couldn’t send email.');
    [...el.querySelectorAll('button')].find((b) => b.textContent!.trim() === 'Retry email')!.click();
    http.expectOne({ method: 'POST', url: '/api/workflows/r1/retry-email' }).flush(null);
    TestBed.tick();
    http.expectOne('/api/workflows/r1/notices').flush([]);
    TestBed.resetTestingModule();
  });
});
