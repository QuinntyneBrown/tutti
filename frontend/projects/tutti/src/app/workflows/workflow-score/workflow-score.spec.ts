// Traces to: L2-269
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { WorkflowScore } from './workflow-score';

const score = {
  jobsCompleted: 4, elapsedMs: 60_000, agentMs: 50_000, waitingMs: 10_000,
  interventions: 1, jobsPerIntervention: 4, drawnPauses: 1, causes: {}, sleptMs: 42 * 60_000,
};

async function render(runId?: string) {
  TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  const fixture = TestBed.createComponent(WorkflowScore);
  if (runId) fixture.componentRef.setInput('runId', runId);
  fixture.detectChanges();
  return { fixture, http: TestBed.inject(HttpTestingController), el: fixture.nativeElement as HTMLElement };
}

describe('WorkflowScore', () => {
  it('shows a run with its drawn pause and says when it is estimated', async () => {
    const { fixture, http, el } = await render('r1');
    http.expectOne('/api/workflows/r1/score').flush({ ...score, estimated: true });
    await fixture.whenStable();
    expect(el.textContent).toContain('Run score');
    expect(el.textContent).toContain('1 drawn pause, not counted.');
    expect(el.textContent).toContain('This computer slept for 42 min 00 s during the run.');
    expect(el.textContent).toContain('Estimated. This run started before Tutti recorded interventions.');
    expect(el.querySelector('a[download]')).toBeNull();
  });

  it('switches this computer’s period and links to its export', async () => {
    const { fixture, http, el } = await render();
    http.expectOne('/api/workflows/score?days=7').flush({ ...score, runs: [], estimatedRuns: 0 });
    await fixture.whenStable();
    expect(el.textContent).toContain('No finished runs in this period.');
    [...el.querySelectorAll<HTMLElement>('[role=radio]')][1].click();
    fixture.detectChanges();
    http.expectOne('/api/workflows/score?days=30').flush({ ...score, runs: [{}, {}], estimatedRuns: 2 });
    await fixture.whenStable();
    expect(el.textContent).toContain('2 of these runs are estimated. They started before');
    expect(el.querySelector('a[download]')!.getAttribute('href')).toBe('/api/workflows/score?days=30&download=true');
  });
});
