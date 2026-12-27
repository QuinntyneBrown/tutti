import type { WorkflowCard, WorkflowRun } from '../../workflows/workflow';
import { runLook, type Look } from '../tablet-view';

/** A step of a run, with its status in words and the page it opens. */
export interface RunStep {
  readonly id: number;
  readonly title: string;
  readonly status: string;
  readonly look: Look;
  readonly href: string | null;
}

const WORDS: Record<string, string> = {
  Blocked: 'Not started',
  Queued: 'Waiting for a computer',
  Paused: 'Waiting for you',
  'Needs review': 'Waiting for you',
};

/** The cards in the order they run: each after everything it waits for, and otherwise as they were drawn. */
export function inOrder(cards: readonly WorkflowCard[]): WorkflowCard[] {
  const ordered: WorkflowCard[] = [];
  const seen = new Set<number>();
  const visit = (card: WorkflowCard) => {
    if (seen.has(card.id)) return;
    seen.add(card.id);
    for (const id of card.after) {
      const before = cards.find((c) => c.id === id);
      if (before) visit(before);
    }
    ordered.push(card);
  };
  cards.forEach(visit);
  return ordered;
}

export function runSteps(run: WorkflowRun | null): RunStep[] {
  if (!run) return [];
  return inOrder(run.definition.cards).map((card) => {
    const pause = run.pauses?.find((p) => p.cardId === card.id);
    const nested = run.subRuns?.find((s) => s.cardId === card.id);
    // A step that ran more than once shows its last job.
    const job = run.jobs.filter((j) => j.cardId === card.id).at(-1);
    const status = pause?.status ?? nested?.status ?? job?.status ?? 'Blocked';
    return {
      id: card.id,
      title: card.title || card.workflow?.title || `Step ${card.id}`,
      status: WORDS[status] ?? status,
      look: runLook(status),
      href: nested?.runId
        ? '/tablet/workflows/' + encodeURIComponent(nested.runId)
        : job
          ? '/tablet/jobs/' + encodeURIComponent(job.jobId)
          : null,
    };
  });
}
