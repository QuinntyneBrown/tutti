// Traces to: L2-282
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { text, type } from '../../testing/dom';
import { WorkflowLimitsPanel, type WorkflowBudget } from './workflow-limits';

const HOUR = 3_600_000;
const used: WorkflowBudget = {
  limits: { elapsedHours: 10 },
  elapsedMs: 8 * HOUR,
  agentMs: HOUR,
  attempts: 4,
  usageUsd: null,
  unreported: [],
  near: ['elapsed'],
  reached: [],
  held: 0,
};

const click = (root: HTMLElement, label: string) =>
  [...root.querySelectorAll('button')].find((b) => text(b) === label)!.click();

async function show(budget: WorkflowBudget, active = true) {
  TestBed.configureTestingModule({
    providers: [provideHttpClient(), provideHttpClientTesting()],
  });
  const fixture = TestBed.createComponent(WorkflowLimitsPanel);
  fixture.componentRef.setInput('runId', 'r1');
  fixture.componentRef.setInput('active', active);
  const http = TestBed.inject(HttpTestingController);
  fixture.detectChanges();
  http.expectOne('/api/workflows/r1/limits').flush(budget);
  await fixture.whenStable();
  fixture.detectChanges();
  return { fixture, http, root: fixture.nativeElement as HTMLElement };
}

describe('Limits of a run', () => {
  it('says once most of a limit is used', async () => {
    const { root } = await show(used);
    expect(text(root)).toContain('Elapsed time: 80% of the limit used. 8 h 00 min of 10 h.');
    expect(text(root)).not.toContain('Stop run');
  });

  it('asks to raise a reached limit, and sends the new one', async () => {
    const { root, fixture, http } = await show({ ...used, near: [], reached: ['elapsed'], held: 6 });
    expect(text(root)).toContain('the limit of 10 h is reached. Running jobs will finish. 6 steps are held.');
    click(root, 'Raise limit');
    fixture.detectChanges();
    const input = root.querySelector('input')!;
    type(input, '0');
    fixture.detectChanges();
    expect(text(root)).toContain('Enter a number above 0, or leave it empty.');
    const save = [...root.querySelectorAll('button')].find((b) => text(b) === 'Save limits')!;
    expect(save.disabled).toBe(true);
    type(input, '16');
    fixture.detectChanges();
    save.click();
    const request = http.expectOne({ method: 'POST', url: '/api/workflows/r1/limits' });
    expect(request.request.body).toEqual({ elapsedHours: 16 });
  });

  it('stops the run, and says when it could not', async () => {
    const { root, fixture, http } = await show({ ...used, near: [], reached: ['elapsed'], held: 1 });
    click(root, 'Stop run');
    http
      .expectOne('/api/workflows/r1/stop')
      .flush(null, { status: 503, statusText: 'Unavailable' });
    await fixture.whenStable();
    fixture.detectChanges();
    expect(text(root.querySelector('[role=alert]')!)).toBe('Couldn’t stop the run.');
  });

  it('never shows unknown usage as zero', async () => {
    const { root } = await show(
      { ...used, limits: { usageUsd: 20 }, near: [], unreported: ['copilot'] },
      false,
    );
    expect(text(root)).toContain('Unavailable of $20.00');
    expect(text(root)).toContain('Not all of Copilot’s usage was reported');
    expect(text(root)).not.toContain('Change limits');
  });
});
