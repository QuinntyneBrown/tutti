export interface TimelineBounds {
  readonly start: number;
  readonly end: number;
}

export type TimelineMode = 'fixed' | 'realtime';
export type TimelineTone = 'neutral' | 'info' | 'success' | 'warning' | 'danger';

export interface TimelineEvent {
  readonly id: string;
  readonly label: string;
  readonly start: number;
  readonly end?: number;
  readonly tone?: TimelineTone;
}

export interface TimeStripTrack {
  readonly id: string;
  readonly label: string;
  readonly heightPx?: number;
  readonly events: readonly TimelineEvent[];
}

export interface TimelineTick {
  readonly timestamp: number;
  readonly percent: number;
  readonly label: string;
}

export function formatUtcTime(ts: number): string {
  return new Date(ts).toISOString().slice(11, 19);
}

export function percentForTime(ts: number, bounds: TimelineBounds): number {
  const span = bounds.end - bounds.start;
  if (span <= 0) return 0;
  return ((ts - bounds.start) / span) * 100;
}

export function computeAxisTicks(bounds: TimelineBounds, count = 5): readonly TimelineTick[] {
  const safeCount = Math.max(2, count);
  const span = Math.max(1, bounds.end - bounds.start);
  const ticks: TimelineTick[] = [];
  for (let i = 0; i < safeCount; i++) {
    const ratio = i / (safeCount - 1);
    const ts = bounds.start + span * ratio;
    ticks.push({
      timestamp: ts,
      percent: Math.round(ratio * 10000) / 100,
      label: formatUtcTime(ts),
    });
  }
  return ticks;
}

export function clampEventSpan(
  ev: TimelineEvent,
  bounds: TimelineBounds,
): { visible: boolean; leftPercent: number; widthPercent: number | null } {
  const startPct = percentForTime(ev.start, bounds);
  if (ev.end === undefined || ev.end <= ev.start) {
    if (startPct < 0 || startPct > 100) {
      return { visible: false, leftPercent: 0, widthPercent: null };
    }
    return { visible: true, leftPercent: Math.round(startPct * 100) / 100, widthPercent: null };
  }
  const endPct = percentForTime(ev.end, bounds);
  if (endPct < 0 || startPct > 100) {
    return { visible: false, leftPercent: 0, widthPercent: 0 };
  }
  const left = Math.max(0, startPct);
  const right = Math.min(100, endPct);
  return {
    visible: true,
    leftPercent: Math.round(left * 100) / 100,
    widthPercent: Math.max(1, Math.round((right - left) * 100) / 100),
  };
}
