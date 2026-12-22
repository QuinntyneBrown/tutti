import { TimelineBounds, percentForTime } from '../timeline/timeline-model';

export type ActivityStatus = 'planned' | 'in-progress' | 'completed' | 'aborted';
export type TemporalState = 'past' | 'current' | 'upcoming';

export interface PlanActivity {
  readonly id: string;
  readonly group: string;
  readonly name: string;
  readonly start: number;
  readonly end: number;
  readonly status: ActivityStatus;
  readonly progress?: number;
  readonly notes?: string;
}

export interface ActivityUpdateRequest {
  readonly id: string;
  readonly status: ActivityStatus;
  readonly durationMinutes: number;
  readonly progress: number;
}

export interface PlanSummary {
  readonly total: number;
  readonly past: number;
  readonly current: number;
  readonly upcoming: number;
  readonly planned: number;
  readonly inProgress: number;
  readonly completed: number;
  readonly aborted: number;
  readonly overallProgress: number;
}

export function computeTemporalState(activity: PlanActivity, nowMs: number): TemporalState {
  if (nowMs < activity.start) return 'upcoming';
  if (nowMs >= activity.end) return 'past';
  return 'current';
}

export function computeActivityDurationMs(activity: PlanActivity): number {
  return Math.max(0, activity.end - activity.start);
}

export function formatDuration(ms: number): string {
  const safe = Math.max(0, Math.round(ms / 1000));
  if (safe < 60) return `${safe}s`;
  const mins = Math.floor(safe / 60);
  const remSec = safe % 60;
  if (mins < 60) return remSec === 0 ? `${mins}m` : `${mins}m ${remSec}s`;
  const hrs = Math.floor(mins / 60);
  const remMin = mins % 60;
  return remMin === 0 ? `${hrs}h` : `${hrs}h ${remMin}m`;
}

export function computeBarSpan(
  activity: PlanActivity,
  bounds: TimelineBounds,
): { visible: boolean; leftPercent: number; widthPercent: number } {
  const s = percentForTime(activity.start, bounds);
  const e = percentForTime(activity.end, bounds);
  if (e < 0 || s > 100) return { visible: false, leftPercent: 0, widthPercent: 0 };
  const left = Math.max(0, s);
  const right = Math.min(100, e);
  return {
    visible: true,
    leftPercent: Math.round(left * 100) / 100,
    widthPercent: Math.max(2, Math.round((right - left) * 100) / 100),
  };
}

export function computePlanSummary(activities: readonly PlanActivity[], nowMs: number): PlanSummary {
  let past = 0;
  let current = 0;
  let upcoming = 0;
  let planned = 0;
  let inProgress = 0;
  let completed = 0;
  let aborted = 0;
  let progressSum = 0;

  for (const a of activities) {
    const t = computeTemporalState(a, nowMs);
    if (t === 'past') past++;
    else if (t === 'current') current++;
    else upcoming++;

    if (a.status === 'planned') planned++;
    else if (a.status === 'in-progress') inProgress++;
    else if (a.status === 'completed') completed++;
    else aborted++;

    const p = a.progress ?? (a.status === 'completed' ? 100 : 0);
    progressSum += Math.max(0, Math.min(100, p));
  }

  return {
    total: activities.length,
    past,
    current,
    upcoming,
    planned,
    inProgress,
    completed,
    aborted,
    overallProgress: activities.length === 0 ? 0 : Math.round(progressSum / activities.length),
  };
}
