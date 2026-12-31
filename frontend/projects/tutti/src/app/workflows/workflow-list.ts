import { causeLabel, type Sort } from '@tutti/components';
import { recurrence, type ScheduleSummary } from '../scheduling/schedule';
import { cadence } from './interval';
import type { WorkflowSchedule, WorkflowSummary, WorkflowTemplateSummary } from './workflow';

/** What the Workflows page shows of a stored title: "Harbour · Visual research" is Visual research in Harbour. */
export interface Named {
  readonly name: string;
  readonly project: string;
}
export type RunRow = WorkflowSummary & Named & {
    readonly needsYou: boolean;
    /** Why it waits or failed, or nothing. */
    readonly why: string;
    /** Milliseconds from its start to its last job's end, or to now; null when no job ended. */
    readonly took: number | null;
  };
export type TemplateRow = WorkflowTemplateSummary & Named;
export interface ScheduleRow extends Named {
  readonly id: string;
  readonly loop: boolean;
  readonly nextAt: string;
  readonly every: string;
  readonly lastId?: string;
}

export const RUN_FILTERS = [
  { id: 'all', label: 'All' },
  { id: 'needs', label: 'Needs you' },
  { id: 'running', label: 'Working', statuses: ['Running', 'Queued', 'Blocked', 'Paused', 'Needs review'] },
  { id: 'succeeded', label: 'Done', statuses: ['Succeeded', 'Completed with gaps', 'Failed', 'Cancelled'] },
  { id: 'failed', label: 'Past errors', statuses: ['Failed'] },
  { id: 'cancelled', label: 'Withdrawals', statuses: ['Cancelled'] },
] as const;
export type RunFilter = (typeof RUN_FILTERS)[number]['id'];

/** Splits a title into its project and name, without the Markdown that a prompt may start with. */
export function named(title: string): Named {
  const line = title.trim().split(/\r?\n/, 1)[0];
  const plain = line.replace(/^(?:(?:#{1,6}|>|[-*+])\s+)+/, '').replace(/\*\*|`/g, '').trim() || line;
  const at = plain.indexOf(' · ');
  return at > 0
    ? { project: plain.slice(0, at).trim(), name: plain.slice(at + 3).trim() }
    : { project: '', name: plain };
}

/** Which runs are of one workflow: those of its template, or with its title when there was none. */
export function workflowOf(run: WorkflowSummary): string {
  return run.templateId ?? 'title ' + run.title;
}

function why({ status, step, cause }: WorkflowSummary): string {
  if (!step) return '';
  if (status === 'Blocked') return `Waiting for “${step}”` + (cause ? ` and ${cause}` : '');
  if (status === 'Paused') return `Waiting at “${step}”`;
  if (status === 'Needs review') return `Tasks to check from “${step}”`;
  return `Failed at “${step}”` + (cause && cause !== 'unknown' ? ' · ' + causeLabel(cause) : '');
}

/** A paused run or one to review always needs the owner. A failure does until its workflow runs again. */
export function runRows(runs: readonly WorkflowSummary[], now = Date.now()): RunRow[] {
  const newest = new Map<string, WorkflowSummary>();
  for (const run of runs) {
    const last = newest.get(workflowOf(run));
    if (!last || Date.parse(run.createdAt) > Date.parse(last.createdAt)) newest.set(workflowOf(run), run);
  }
  return runs.map((run) => ({
    ...run,
    ...named(run.title),
    why: why(run),
    took: run.endedAt
      ? Date.parse(run.endedAt) - Date.parse(run.createdAt)
      : run.hasPendingWork
        ? now - Date.parse(run.createdAt)
        : null,
    needsYou:
      !!run.hasPauses ||
      run.status === 'Paused' ||
      run.status === 'Needs review' ||
      (run.status === 'Failed' && !run.dismissed && newest.get(workflowOf(run)) === run),
  }));
}

export function scheduleRows(
  loops: readonly WorkflowSchedule[],
  schedules: readonly ScheduleSummary[],
): ScheduleRow[] {
  return [
    ...loops
      .filter((loop) => !loop.stopped)
      .map((loop) => ({
        ...named(loop.title),
        id: loop.id,
        loop: true,
        nextAt: loop.nextAt,
        every: cadence(loop.seconds),
        lastId: loop.lastRunId,
      })),
    ...schedules
      .filter((item) => item.kind === 'workflow')
      .map((item) => ({
        ...named(item.title),
        id: item.id,
        loop: false,
        nextAt: item.nextAt,
        every: recurrence(item),
        lastId: item.lastId,
      })),
  ];
}

export function inFilter(run: RunRow, filter: RunFilter): boolean {
  if (filter === 'all') return true;
  if (filter === 'needs') return run.needsYou;
  const found = RUN_FILTERS.find((f) => f.id === filter)!;
  return 'statuses' in found && (found.statuses as readonly string[]).includes(run.status);
}

/** Every word of the search is somewhere in the name or project. */
export function matches(row: Named, search: string, project: string): boolean {
  if (project && row.project !== project) return false;
  const text = (row.name + ' ' + row.project).toLowerCase();
  return search.toLowerCase().split(/\s+/).every((word) => text.includes(word));
}

export function sorted<T>(rows: readonly T[], sort: Sort, by: (row: T) => string | number): T[] {
  const way = sort.direction === 'asc' ? 1 : -1;
  return [...rows].sort((a, b) => {
    const [x, y] = [by(a), by(b)];
    return way * (typeof x === 'string' ? x.localeCompare(y as string, undefined, { numeric: true }) : x - (y as number));
  });
}

/** The templates used last first, and those that never ran by name. */
export function byLastRun(rows: readonly TemplateRow[]): TemplateRow[] {
  const at = (row: TemplateRow) => (row.lastRun ? Date.parse(row.lastRun.createdAt) : 0);
  return [...rows].sort((a, b) => at(b) - at(a) || a.name.localeCompare(b.name));
}

const clock = new Intl.DateTimeFormat(undefined, { timeStyle: 'short' });
const day = new Intl.DateTimeFormat(undefined, { month: 'short', day: 'numeric' });
const dayOfYear = new Intl.DateTimeFormat(undefined, { month: 'short', day: 'numeric', year: 'numeric' });
const full = new Intl.DateTimeFormat(undefined, { dateStyle: 'full', timeStyle: 'short' });

/** "Today, 7:10 AM", "Yesterday, …", "Tomorrow, …" or "Dec 22, …", with the year when it is another one. */
export function relativeDay(value: string, now = new Date()): string {
  const date = new Date(value);
  const days = Math.round(
    (Date.UTC(date.getFullYear(), date.getMonth(), date.getDate()) -
      Date.UTC(now.getFullYear(), now.getMonth(), now.getDate())) /
      86_400_000,
  );
  const names: Record<number, string> = { [-1]: 'Yesterday', 0: 'Today', 1: 'Tomorrow' };
  const label = names[days] ?? (date.getFullYear() === now.getFullYear() ? day : dayOfYear).format(date);
  return label + ', ' + clock.format(date);
}

/** "42 s", "24 min", "2 h 20 min" or "3 d 4 h": enough to compare runs. */
export function span(ms: number | null): string {
  if (ms === null) return '—';
  const seconds = Math.max(0, Math.floor(ms / 1000));
  const minutes = Math.floor(seconds / 60);
  const hours = Math.floor(minutes / 60);
  if (!minutes) return seconds + ' s';
  if (!hours) return minutes + ' min';
  return hours < 48 ? `${hours} h ${minutes % 60} min` : `${Math.floor(hours / 24)} d ${hours % 24} h`;
}

/** "5 of 8 jobs" until the run is over, then "8 jobs". */
export function progress(run: WorkflowSummary): string {
  const jobs = run.count + (run.count === 1 ? ' job' : ' jobs');
  const total = run.hasPendingWork && run.ended !== undefined ? run.ended + ' of ' + jobs : jobs;
  return run.cancelling ? total + ' · ' + run.cancelling + ' cancelling' : total;
}

export function fullDate(value: string): string {
  return full.format(new Date(value));
}
