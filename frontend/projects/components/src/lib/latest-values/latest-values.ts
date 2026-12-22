import type { TelemetryLimitState } from '../streaming-table/streaming-table';
import type { TimeBounds } from '../time-conductor/time-conductor';

export interface LatestSource {
  readonly id: string;
  readonly name: string;
  readonly unit?: string;
  readonly group?: string;
}

export interface LatestSample {
  readonly sourceId: string;
  readonly timestamp: number;
  readonly value: string | number | null;
  readonly limit?: TelemetryLimitState;
  readonly stale?: boolean;
}

export interface LatestEntry {
  readonly source: LatestSource;
  readonly sample: LatestSample | null;
}

/**
 * Selects the single highest-timestamp sample per source inside `bounds` (L2-223).
 * Older out-of-order samples never overwrite newer readings; removed sources are omitted.
 */
export function reduceLatestEntries(
  sources: readonly LatestSource[],
  samples: readonly LatestSample[],
  bounds: TimeBounds | null,
): LatestEntry[] {
  const best = new Map<string, LatestSample>();
  for (const s of samples) {
    if (bounds && (s.timestamp < bounds.start || s.timestamp > bounds.end)) continue;
    const prev = best.get(s.sourceId);
    if (!prev || s.timestamp >= prev.timestamp) {
      best.set(s.sourceId, s);
    }
  }
  return sources.map((source) => ({ source, sample: best.get(source.id) ?? null }));
}

export function formatLatestValue(entry: LatestEntry): string {
  const val = entry.sample?.value;
  if (val === null || val === undefined || val === '') return '—';
  return entry.source.unit ? `${val} ${entry.source.unit}` : String(val);
}

export function formatLatestTime(entry: LatestEntry): string {
  if (!entry.sample) return '—';
  return new Date(entry.sample.timestamp).toISOString().slice(11, 19) + ' UTC';
}

export function latestStateText(entry: LatestEntry): string {
  if (!entry.sample) return 'No sample';
  const parts: string[] = [];
  if (entry.sample.limit === 'danger') parts.push('Critical');
  else if (entry.sample.limit === 'warning') parts.push('Warning');
  if (entry.sample.stale) parts.push('Stale');
  return parts.length ? parts.join(' · ') : 'Nominal';
}

export function latestStateTone(entry: LatestEntry): 'neutral' | 'warning' | 'danger' {
  if (entry.sample?.limit === 'danger') return 'danger';
  if (entry.sample?.limit === 'warning') return 'warning';
  return 'neutral';
}
