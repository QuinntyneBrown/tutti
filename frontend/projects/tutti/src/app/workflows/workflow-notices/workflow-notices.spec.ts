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
});
