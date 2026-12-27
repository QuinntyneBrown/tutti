// Traces to: L2-301 AC4
import type { WorkflowCard, WorkflowRun } from '../../workflows/workflow';
import { runSteps } from './run-steps';

const card = (id: number, after: number[], more: Partial<WorkflowCard> = {}): WorkflowCard => ({
  id, after, title: 'Step ' + id, prompt: '', kind: 'implement', x: 0, y: 0, ...more,
});

describe('runSteps', () => {
  it('lists each step after the ones it waits for, with its status in words', () => {
    const run = {
      definition: { title: 'Release', cards: [card(3, [2]), card(1, []), card(2, [1], { kind: 'pause' }), card(4, [3], { kind: 'workflow' })] },
      jobs: [{ cardId: 1, jobId: 'a', status: 'Failed' }, { cardId: 1, jobId: 'b', status: 'Succeeded' }],
      pauses: [{ cardId: 2, status: 'Paused', email: 'Off' }],
      subRuns: [{ cardId: 4, runId: 'r', status: 'Blocked' }],
    } as unknown as WorkflowRun;
    expect(runSteps(run).map(({ id, status, href }) => [id, status, href])).toEqual([
      [1, 'Succeeded', '/tablet/jobs/b'],
      [2, 'Waiting for you', null],
      [3, 'Not started', null],
      [4, 'Not started', '/tablet/workflows/r'],
    ]);
  });

  it('ends on steps that wait for each other', () => {
    const run = { definition: { title: '', cards: [card(1, [2]), card(2, [1])] }, jobs: [] } as unknown as WorkflowRun;
    expect(runSteps(run)).toHaveLength(2);
  });
});
