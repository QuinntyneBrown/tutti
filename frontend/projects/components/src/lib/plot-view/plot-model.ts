export interface PlotPoint {
  readonly timestamp: number;
  readonly value: number | null;
}

export interface PlotLimitLine {
  readonly value: number;
  readonly label: string;
  readonly tone: 'warning' | 'danger';
}

export interface PlotSeries {
  readonly id: string;
  readonly name: string;
  readonly unit?: string;
  readonly color?: string;
  readonly points: readonly PlotPoint[];
  readonly visible?: boolean;
  readonly interpolation?: 'linear' | 'step';
  readonly showMarkers?: boolean;
  readonly showLines?: boolean;
  readonly yAxisId?: string;
}

export interface StackedPlotPane {
  readonly id: string;
  readonly title: string;
  readonly series: readonly PlotSeries[];
  readonly limits?: readonly PlotLimitLine[];
}

export interface PlotLegendEntry {
  readonly id: string;
  readonly name: string;
  readonly color: string;
  readonly unit?: string;
  readonly value: number | null;
  readonly visible: boolean;
}

export const PLOT_DEFAULT_COLORS: readonly string[] = [
  'var(--palette-signal-500)',
  'var(--palette-amber-300)',
  'var(--palette-green-500)',
  'var(--palette-red-500)',
  'var(--palette-gray-500)',
];

/** Splits a series into contiguous non-null runs so gaps break the polyline (L2-224). */
export function splitSeriesRuns(points: readonly PlotPoint[]): { timestamp: number; value: number }[][] {
  const runs: { timestamp: number; value: number }[][] = [];
  let current: { timestamp: number; value: number }[] = [];
  for (const p of points) {
    if (p.value === null || !Number.isFinite(p.value)) {
      if (current.length) {
        runs.push(current);
        current = [];
      }
    } else {
      current.push({ timestamp: p.timestamp, value: p.value });
    }
  }
  if (current.length) runs.push(current);
  return runs;
}

/** Finds the nearest point value at or before `cursorTime`, or latest non-null when cursor is null. */
export function valueAtCursor(points: readonly PlotPoint[], cursorTime: number | null): number | null {
  if (!points.length) return null;
  if (cursorTime === null) {
    for (let i = points.length - 1; i >= 0; i--) {
      if (points[i].value !== null && Number.isFinite(points[i].value)) return points[i].value;
    }
    return null;
  }
  let best: PlotPoint | null = null;
  let bestDist = Infinity;
  for (const p of points) {
    const dist = Math.abs(p.timestamp - cursorTime);
    if (dist < bestDist) {
      bestDist = dist;
      best = p;
    }
  }
  return best?.value ?? null;
}
