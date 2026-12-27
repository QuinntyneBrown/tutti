// Traces to: L2-269
import { TestBed } from '@angular/core/testing';
import { RunScore, formatSpan } from './run-score';

const figures = {
  jobsCompleted: 42,
  elapsedMs: 7_500_000,
  agentMs: 18_000_000,
  waitingMs: 192_000,
  interventions: 2,
  jobsPerIntervention: 21,
  causes: { cancelled: 1, 'usage-limit': 3 },
};

async function render(inputs: Record<string, unknown>) {
  const fixture = TestBed.createComponent(RunScore);
  for (const [name, value] of Object.entries(inputs)) fixture.componentRef.setInput(name, value);
  await fixture.whenStable();
  return { fixture, el: fixture.nativeElement as HTMLElement };
}

describe('RunScore', () => {
  it('labels each figure and lists causes, most frequent first', async () => {
    const { el } = await render({ figures });
    const facts = [...el.querySelectorAll('.run-score__fact')].map((f) => f.textContent!.trim());
    expect(facts).toEqual([
      'Jobs completed42',
      'Elapsed2 h 05 min',
      'Agent time5 h 00 min',
      'Waiting3 min 12 s',
      'Interventions2',
      'Jobs per intervention21',
    ]);
    expect(el.textContent).toContain('Usage limit 3 · Cancelled 1');
    expect(el.getAttribute('aria-label')).toBe('Run score');
  });

  it('says so when nobody intervened, and counts runs for a period', async () => {
    const { el } = await render({
      runs: 7,
      figures: { ...figures, interventions: 0, jobsPerIntervention: null },
    });
    expect(el.textContent).toContain('No interventions');
    expect(el.textContent).toContain('Runs7');
    expect(el.textContent).not.toContain('Elapsed');
  });

  it('says so when the node leaves the figure out', async () => {
    const { el } = await render({ runs: 7, figures: { ...figures, jobsPerIntervention: undefined } });
    expect(el.textContent).toContain('No interventions');
    expect(el.textContent).not.toContain('undefined');
  });

  it('offers another try when it fails to load', async () => {
    const { fixture, el } = await render({ failed: true });
    let retried = 0;
    fixture.componentInstance.retry.subscribe(() => retried++);
    expect(el.querySelector('[role=alert]')!.textContent).toContain('Couldn’t load the score.');
    el.querySelector('button')!.click();
    expect(retried).toBe(1);
  });

  it('formats short, medium and long spans', () => {
    expect([formatSpan(8000), formatSpan(-1), formatSpan(3_599_000)]).toEqual(['8 s', '0 s', '59 min 59 s']);
  });
});
