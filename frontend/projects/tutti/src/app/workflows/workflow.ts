import type { TargetComputer } from '../core/execution-placement';
import type { JobStatus } from '../core/jobs-store';
import type { ModelTier } from '../core/model-tiers';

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
  integerRange?: { minimum: number; maximum?: number };
}
export interface WorkflowParameterValue {
  name: string;
  value: string;
  cardId?: number;
}
/** One question of a pause (L2-286); `options` for a choice only. Required unless it says otherwise. */
export interface WorkflowQuestion {
  name: string;
  text: string;
  type: 'text' | 'choice' | 'choices' | 'files';
  options?: string[];
  required?: boolean;
}
/** What a pause asks besides Continue. Without `backTo`, declining stops the branch. */
export interface WorkflowDecision {
  approval?: boolean;
  backTo?: number;
  rounds?: number;
  questions?: WorkflowQuestion[];
}
export interface DecisionFileRef {
  jobId: string;
  artifactId: string;
  name?: string;
}
export interface PauseDecision {
  decision: 'approved' | 'answered' | 'sent-back' | 'declined';
  at: string;
  reason?: string;
  answers?: Record<string, string | (string | DecisionFileRef)[]>;
}
/** Every step that comes before this one. */
export function stepsBefore(cards: readonly WorkflowCard[], id: number): Set<number> {
  const found = new Set<number>();
  const visit = (step: number) =>
    cards
      .find((c) => c.id === step)
      ?.after.filter((a) => !found.has(a))
      .forEach((a) => {
        found.add(a);
        visit(a);
      });
  visit(id);
  return found;
}
/** The card with only the files of steps that it still runs after. */
export function withLinkedFiles(card: WorkflowCard): WorkflowCard {
  if (!card.filesFrom) return card;
  const filesFrom = card.filesFrom.filter((id) => card.after.includes(id));
  return { ...card, filesFrom: filesFrom.length ? filesFrom : undefined };
}
/** Stops the branch instead where the step to send work back to is no longer a job before the pause. */
export function withReachableDecisions(cards: WorkflowCard[]): WorkflowCard[] {
  return cards.map((card) => {
    const back = card.decision?.backTo;
    if (!back) return card;
    const target = cards.find((c) => c.id === back);
    if (
      target &&
      target.kind !== 'pause' &&
      target.kind !== 'workflow' &&
      stepsBefore(cards, card.id).has(back)
    )
      return card;
    const { backTo: _, rounds: __, ...decision } = card.decision!;
    return { ...card, decision };
  });
}
/** Leaves out the blank lines and spaces of options that are still being typed. */
export function tidyDecision(decision: WorkflowDecision | undefined): WorkflowDecision | undefined {
  if (!decision?.questions) return decision;
  return {
    ...decision,
    questions: decision.questions.map((q) => ({
      ...q,
      options: q.options?.map((o) => o.trim()).filter(Boolean),
    })),
  };
}
/** What is wrong with a pause's questions, or nothing. The node checks the same. */
export function decisionProblem(decision: WorkflowDecision | undefined): string {
  const names = new Set<string>();
  for (const [i, question] of (decision?.questions ?? []).entries()) {
    const label = 'question ' + (i + 1);
    if (!question.text.trim()) return `Enter ${label}.`;
    if (!/^[A-Za-z_][A-Za-z0-9_-]{0,63}$/.test(question.name))
      return `Give ${label} a name that starts with a letter, with letters, digits, - and _ only.`;
    if (names.has(question.name)) return `The name ${question.name} is used twice.`;
    names.add(question.name);
    if (question.type === 'choice' || question.type === 'choices') {
      const options = question.options ?? [];
      if (
        options.length < 2 ||
        options.length > 20 ||
        new Set(options).size !== options.length ||
        options.some((o) => o.length > 200)
      )
        return `Give ${label} 2 to 20 different options.`;
    }
  }
  return '';
}
/** What a step asks for by name (L2-288). */
export interface WorkflowAccess {
  folders?: string[];
  signIns?: string[];
  toolServers?: string[];
}
export interface JobCheck {
  name: string;
  command: string;
  timeoutSeconds: number;
}

/** Collects every verification command in a workflow and its nested workflows (L2-339 AC7). */
export function workflowCheckCommands(definition: WorkflowDefinition | null | undefined): { step: string; name: string; command: string }[] {
  if (!definition) return [];
  const items: { step: string; name: string; command: string }[] = [];
  for (const card of definition.cards) {
    if (card.kind === 'workflow' && card.workflow) {
      items.push(...workflowCheckCommands(card.workflow));
    } else if (card.checks?.length) {
      const step = card.title?.trim() || `Job ${card.id}`;
      for (const c of card.checks) items.push({ step, name: c.name, command: c.command });
    }
  }
  return items;
}

export interface WorkflowCard {
  access?: WorkflowAccess;
  decision?: WorkflowDecision;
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
  kind?: 'pause' | 'workflow';
  after: number[];
  /** The steps in `after` whose published files this one gets (L2-287). */
  filesFrom?: number[];
  modelTier?: ModelTier;
  repository?: { url: string; ref?: string };
  pushBranch?: boolean;
  /** Fail with review-modified if the agent edits, commits or pushes code (L2-338). */
  reviewOnly?: boolean;
  /** Owner-configured verification commands run after the agent ends (L2-339). */
  checks?: JobCheck[];
  /** Optional per-step time limit in seconds (60-14400) (L2-343). */
  timeLimitSeconds?: number;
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
  decisions?: PauseDecision[];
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
  externalOnly?: boolean;
  targetComputer?: TargetComputer;
  requiredAgent?: 'codex';
  modelTier?: ModelTier;
  parameters?: WorkflowParameter[];
  title: string;
  cards: WorkflowCard[];
}
export interface WorkflowSummary {
  localOnly?: boolean;
  externalOnly?: boolean;
  targetComputer?: TargetComputer;
  hasPendingWork?: boolean;
  hasPauses?: boolean;
  id: string;
  title: string;
  createdAt: string;
  count: number;
  status: string;
  /** The owner put this failure aside (L2-295). */
  dismissed?: boolean;
  /** How many jobs ended (L2-294). */
  ended?: number;
  cancelling?: number;
  /** When the last job ended; absent while the run goes on. */
  endedAt?: string;
  /** The step that waits for the owner or failed, and why it failed. */
  step?: string;
  cause?: string;
  templateId?: string;
}
export interface WorkflowTaskBatch {
  parentId: string;
  cardId: number;
  state: 'Waiting' | 'Review' | 'Queued' | 'Empty' | 'Dismissed' | 'Failed' | 'Cancelled';
  tasks: {
    title: string;
    prompt: string;
    jobId?: string;
    status?: JobStatus;
    check?: { outcome?: string; commit?: string };
  }[];
  /** Tasks that need the owner while others go on. */
  held?: WorkflowTaskBatch['tasks'];
  releases?: {
    what: 'first' | 'round' | 'final';
    by: 'owner' | 'policy';
    at: string;
    task?: string;
  }[];
}
import type { ChainLink } from '../core/runs-after';
export interface WorkflowRun {
  lifecycle?: 'Working' | 'Done';
  evaluation?: import('../jobs/evaluation-progress/evaluation-progress').StepEvaluation[];
  runsAfter?: ChainLink[];
  waitingOnIt?: ChainLink[];
  waitReason?: string;
  /** The saved workflow that the run was started from (L2-294). */
  templateId?: string;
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
    steps: {
      cardId: number;
      title: string;
      was: string;
      jobId: string;
      promptEdited?: boolean;
      repair?: boolean;
      sentBack?: boolean;
    }[];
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
  return { id, x, y, prompt: '', title: '', after: [] };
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
  /** Absent when it never ran. */
  lastRun?: { id: string; createdAt: string; status: string };
  hasPauses?: boolean;
  hasWorkflows?: boolean;
  hasPreviousVersion?: boolean;
  id: string;
  revision: number;
  title: string;
  count: number;
}

export interface TemplateSuggestion {
  cardId?: number;
  parameterName?: string;
  targetLabel: string;
  field: 'prompt' | 'pauseInstructions' | 'hint' | 'timeLimitSeconds';
  before: string;
  after: string;
  evidence: string;
}

export interface RefusedSuggestion {
  cardId?: number;
  parameterName?: string;
  field: string;
  reason: string;
}

export interface TemplateImprovementsView {
  runId: string;
  templateId: string;
  jobId: string;
  status: string;
  templateRevision: number;
  suggestions: TemplateSuggestion[];
  refused: RefusedSuggestion[];
  error?: string;
}

/** Applies accepted allowlisted suggestions to a template definition copy (L2-343 AC4, AC5). */
export function applyTemplateSuggestions(
  definition: WorkflowDefinition,
  suggestions: readonly TemplateSuggestion[],
): WorkflowDefinition {
  let cards = definition.cards.map((c) => ({ ...c }));
  let parameters = definition.parameters?.map((p) => ({
    ...p,
    wizard: p.wizard ? { ...p.wizard } : undefined,
  }));
  for (const s of suggestions) {
    if (s.field === 'hint' && s.parameterName && parameters) {
      parameters = parameters.map((p) =>
        p.name === s.parameterName
          ? { ...p, wizard: { ...p.wizard, hint: s.after } }
          : p,
      );
    } else if (s.cardId !== undefined) {
      cards = cards.map((c) => {
        if (c.id !== s.cardId) return c;
        if (s.field === 'prompt' || s.field === 'pauseInstructions') {
          return { ...c, prompt: s.after };
        }
        if (s.field === 'timeLimitSeconds') {
          const seconds = Number.parseInt(s.after, 10);
          return Number.isInteger(seconds) ? { ...c, timeLimitSeconds: seconds } : c;
        }
        return c;
      });
    }
  }
  return { ...definition, cards, parameters };
}

export class SuggestedTemplateDraft {
  constructor(
    readonly template: WorkflowTemplate,
    readonly suggestions: readonly TemplateSuggestion[],
  ) {}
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
