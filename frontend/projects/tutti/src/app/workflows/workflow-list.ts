import type { Sort } from '@tutti/components';
import { recurrence, type ScheduleSummary } from '../scheduling/schedule';
import { cadence } from './interval';
import type { WorkflowSchedule, WorkflowSummary, WorkflowTemplateSummary } from './workflow';

/** What the Workflows page shows of a stored title: "Harbour · Visual research" is Visual research in Harbour. */
export interface Named {
  readonly name: string;
  readonly project: string;
}
export type RunRow = WorkflowSummary & Named & { readonly needsYou: boolean };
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
  { id: 'running', label: 'Running', statuses: ['Running', 'Queued'] },
  { id: 'succeeded', label: 'Succeeded', statuses: ['Succeeded', 'Completed with gaps'] },
  { id: 'failed', label: 'Failed', statuses: ['Failed'] },
  { id: 'cancelled', label: 'Cancelled', statuses: ['Cancelled'] },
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

/** A paused run or one to review always needs the owner. A failure does until its workflow runs again. */
export function runRows(runs: readonly WorkflowSummary[]): RunRow[] {
  const newest = new Map<string, WorkflowSummary>();
  for (const run of runs) {
    const last = newest.get(run.title);
    if (!last || Date.parse(run.createdAt) > Date.parse(last.createdAt)) newest.set(run.title, run);
  }
  return runs.map((run) => ({
    ...run,
    ...named(run.title),
    needsYou:
      !!run.hasPauses ||
      run.status === 'Paused' ||
      run.status === 'Needs review' ||
      (run.status === 'Failed' && newest.get(run.title) === run),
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

export function fullDate(value: string): string {
  return full.format(new Date(value));
}
