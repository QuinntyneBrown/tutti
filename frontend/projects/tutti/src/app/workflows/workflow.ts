import type { JobStatus } from '../core/jobs-store';

export interface WorkflowWizardSettings {
  order?: number;
  question?: string;
  hint?: string;
  tooltip?: string;
  example?: string;
}
export interface WorkflowParameter {
  name: string;
  defaultValue?: string;
  wizard?: WorkflowWizardSettings;
}
export interface WorkflowParameterValue {
  name: string;
  value: string;
  cardId?: number;
}
export interface WorkflowCard {
  emailWhenPaused?: boolean;
  parameters?: WorkflowParameter[];
  loop?: WorkflowLoop;
  generation?: 'auto' | 'review';
  /** What follows when the step fails (L2-276); its branch stops without one. */
  onFailure?: 'continue' | 'repair';
  workflow?: WorkflowDefinition;
  templateId?: string;
  workflowValues?: WorkflowParameterValue[];
  id: number;
  x: number;
  y: number;
  title: string;
  prompt: string;
  kind: string;
  after: number[];
  repository?: { url: string; ref?: string };
  pushBranch?: boolean;
}
export type WorkflowCardType = 'job' | 'loop' | 'pause' | 'workflow';
export function cardType(card: WorkflowCard): WorkflowCardType {
  return card.kind === 'workflow'
    ? 'workflow'
    : card.kind === 'pause'
      ? 'pause'
      : card.loop
        ? 'loop'
        : 'job';
}
export interface WorkflowPause {
  cardId: number;
  status: 'Blocked' | 'Paused' | 'Continued' | 'Cancelled';
  email: 'Off' | 'Pending' | 'Sending' | 'Sent' | 'Failed' | 'Missing';
}
export interface WorkflowSubRun {
  cardId: number;
  runId: string;
  status: string;
  deferred?: boolean;
  title?: string;
  count?: number;
}
/** What a run may do by itself (L1-032). Absent settings are off. */
export interface WorkflowPolicy {
  /** Merge each accepted change into the target branch (L2-278). */
  integrate?: boolean;
  /** What starts without the owner's approval (L2-277). */
  release?: { first?: boolean; rounds?: number; final?: boolean };
  /** The most a run may use (L2-282). */
  limits?: WorkflowLimits;
  /** What the owner gets an email about (L2-281); `stalled` is in minutes. */
  email?: { finished?: boolean; failed?: boolean; review?: boolean; stalled?: number };
}
export interface WorkflowDefinition {
  unattended?: WorkflowPolicy;
  localOnly?: boolean;
  requiredAgent?: 'codex';
  parameters?: WorkflowParameter[];
  title: string;
  cards: WorkflowCard[];
}
export interface WorkflowSummary {
  hasPendingWork?: boolean;
  hasPauses?: boolean;
  id: string;
  title: string;
  createdAt: string;
  count: number;
  status: string;
}
export interface WorkflowTaskBatch {
  parentId: string;
  cardId: number;
  state: 'Waiting' | 'Review' | 'Queued' | 'Empty' | 'Dismissed' | 'Failed' | 'Cancelled';
  tasks: { title: string; kind: string; prompt: string; jobId?: string; status?: JobStatus; check?: { outcome?: string; commit?: string } }[];
  /** Tasks that need the owner while others go on. */
  held?: WorkflowTaskBatch['tasks'];
  releases?: { what: 'first' | 'round' | 'final'; by: 'owner' | 'policy'; at: string; task?: string }[];
}
export interface WorkflowRun {
  hasPendingWork?: boolean;
  pauses?: WorkflowPause[];
  subRuns?: WorkflowSubRun[];
  parentRunId?: string;
  /** The client that started the run (L2-285); absent when the owner did. */
  client?: { id: string; name: string };
  parentCardId?: number;
  source?: WorkflowDefinition;
  taskLists?: WorkflowTaskBatch[];
  resumes?: {
    at: string;
    steps: { cardId: number; title: string; was: string; jobId: string; promptEdited?: boolean; repair?: boolean }[];
  }[];
  count?: number;
  schedule?: WorkflowSchedule;
  id: string;
  definition: WorkflowDefinition;
  createdAt: string;
  jobs: { cardId: number; jobId: string; status: JobStatus; deferred?: boolean }[];
  status: string;
}

export const MAX_CARDS = 32;
export const MAX_NESTING_DEPTH = 4;
export const MAX_TOTAL_CARDS = 128;
export const CARD_WIDTH = 208;
export const CARD_HEIGHT = 104;

export interface WorkflowLimits {
  elapsedHours?: number;
  agentHours?: number;
  attempts?: number;
  usageUsd?: number;
}

/** Whether every limit is one that the node accepts. */
export function validLimits(limits: WorkflowLimits = {}): boolean {
  return Object.entries(limits).every(
    ([name, n]) => n > 0 && n <= 1_000_000 && (name !== 'attempts' || Number.isInteger(n)),
  );
}

/** Whether a job of the workflow creates a list that waits for the owner's approval. */
export function heldLists(cards: WorkflowCard[]): boolean {
  return cards.some((c) =>
    c.workflow ? !c.workflow.unattended && heldLists(c.workflow.cards) : c.generation === 'review',
  );
}

/** Whether a job of the workflow creates a list whose changes are reviewed. */
export function reviewedLists(cards: WorkflowCard[]): boolean {
  return cards.some((c) =>
    c.workflow
      ? !c.workflow.unattended && reviewedLists(c.workflow.cards)
      : !!c.generation && /^@issue-graph\r?\n@quality-gate\r?\n/.test(c.prompt),
  );
}

export function hasLoop(definition: WorkflowDefinition): boolean {
  return definition.cards.some((c) => !!c.loop || (c.workflow ? hasLoop(c.workflow) : false));
}

export function nestedDepth(definition: WorkflowDefinition): number {
  let max = 0;
  for (const card of definition.cards) {
    if (card.kind === 'workflow' && card.workflow)
      max = Math.max(max, 1 + nestedDepth(card.workflow));
  }
  return max;
}

export function totalNestedCards(cards: WorkflowCard[]): number {
  let count = cards.length;
  for (const card of cards) {
    if (card.kind === 'workflow' && card.workflow) count += totalNestedCards(card.workflow.cards);
  }
  return count;
}

export function newCard(id: number, x = 40, y = 60): WorkflowCard {
  return { id, x, y, prompt: '', title: '', kind: 'implement', after: [] };
}

/** The graph points to predecessors. Adding from → to must not make from its own ancestor. */
export function checkLink(cards: WorkflowCard[], from: number, to: number): string {
  const map = new Map(cards.map((card) => [card.id, card]));
  if (map.get(to)?.after.includes(from)) return 'These jobs are already connected.';
  const pending = [from];
  const seen = new Set<number>();
  while (pending.length) {
    const id = pending.pop()!;
    if (id === to) return 'This connection would create a cycle.';
    if (seen.has(id)) continue;
    seen.add(id);
    pending.push(...map.get(id)!.after);
  }
  return '';
}

/** Place each card after the deepest of its prerequisites and center parallel branches. */
export function arrange(cards: WorkflowCard[]): WorkflowCard[] {
  const depths = new Map<number, number>();
  const columns = new Map<number, number[]>();
  const depth = (card: WorkflowCard): number => {
    if (!depths.has(card.id)) {
      depths.set(
        card.id,
        Math.max(0, ...card.after.map((id) => 1 + depth(cards.find((c) => c.id === id)!))),
      );
    }
    return depths.get(card.id)!;
  };
  for (const card of cards) {
    const x = depth(card);
    if (!columns.has(x)) columns.set(x, []);
    columns.get(x)!.push(card.id);
  }
  const tallest = Math.max(...Array.from(columns.values(), (ids) => ids.length));
  return cards.map((card) => {
    const column = columns.get(depth(card))!;
    const row = (tallest - column.length) / 2 + column.indexOf(card.id);
    return { ...card, x: 40 + depth(card) * (CARD_WIDTH + 100), y: 60 + row * (CARD_HEIGHT + 96) };
  });
}

export interface WorkflowTemplate {
  id: string;
  revision: number;
  definition: WorkflowDefinition;
}

export interface WorkflowTemplateSummary {
  hasPauses?: boolean;
  hasWorkflows?: boolean;
  id: string;
  revision: number;
  title: string;
  count: number;
}

export const templatesUrl = '/api/workflows/templates';

export interface WorkflowLoop {
  interval: string;
  seconds: number;
  scope: 'prompt' | 'branch' | 'workflow';
}
export interface WorkflowSchedule {
  id: string;
  title: string;
  lastRunId: string;
  seconds: number;
  nextAt: string;
  stopped: boolean;
}

export const loopsUrl = '/api/workflows/loops';
