import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { TimeAxis } from '../time-axis/time-axis';
import { TimeStripRow } from '../time-strip-row/time-strip-row';
import { TimeStripTrack, TimelineBounds, TimelineMode } from '../timeline/timeline-model';

@Component({
  selector: 'tutti-time-strip-view',
  standalone: true,
  imports: [TimeAxis, TimeStripRow],
  templateUrl: './time-strip-view.html',
  styleUrl: './time-strip-view.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TimeStripView {
  readonly title = input<string>('Timeline');
  readonly globalBounds = input.required<TimelineBounds>();
  readonly independentBounds = input<TimelineBounds | null>(null);
  readonly useIndependentBounds = input<boolean>(false);
  readonly mode = input<TimelineMode>('fixed');
  readonly tracks = input<readonly TimeStripTrack[]>([]);
  readonly selectedEventId = input<string | null>(null);
  readonly restricted = input<boolean>(false);

  readonly modeChange = output<TimelineMode>();
  readonly useIndependentBoundsChange = output<boolean>();
  readonly independentBoundsChange = output<TimelineBounds>();
  readonly tracksChange = output<readonly TimeStripTrack[]>();
  readonly selectedEventIdChange = output<string>();

  readonly activeBounds = computed<TimelineBounds>(() => {
    if (this.useIndependentBounds() && this.independentBounds()) {
      return this.independentBounds()!;
    }
    return this.globalBounds();
  });

  readonly selectedEventLabel = computed(() => {
    const id = this.selectedEventId();
    if (!id) return null;
    for (const track of this.tracks()) {
      const found = track.events.find((e) => e.id === id);
      if (found) return `${track.label}: ${found.label}`;
    }
    return null;
  });

  setMode(mode: TimelineMode): void {
    if (this.restricted()) return;
    this.modeChange.emit(mode);
  }

  toggleIndependent(checked: boolean): void {
    if (this.restricted()) return;
    this.useIndependentBoundsChange.emit(checked);
    if (checked && !this.independentBounds()) {
      this.independentBoundsChange.emit({ ...this.globalBounds() });
    }
  }

  zoomIndependent(factor: number): void {
    if (this.restricted() || !this.useIndependentBounds()) return;
    const b = this.activeBounds();
    const mid = (b.start + b.end) / 2;
    const half = Math.max(1000, ((b.end - b.start) / 2) * factor);
    this.independentBoundsChange.emit({
      start: Math.round(mid - half),
      end: Math.round(mid + half),
    });
  }

  onRowHeightChange(trackId: string, heightPx: number): void {
    this.tracksChange.emit(
      this.tracks().map((t) => (t.id === trackId ? { ...t, heightPx } : t)),
    );
  }
}
