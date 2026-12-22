import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { EventTrackView } from '../event-track-view/event-track-view';
import { TimeStripTrack, TimelineBounds } from '../timeline/timeline-model';

const MIN_ROW_PX = 48;
const MAX_ROW_PX = 280;
const STEP_PX = 16;

@Component({
  selector: 'tutti-time-strip-row',
  standalone: true,
  imports: [EventTrackView],
  templateUrl: './time-strip-row.html',
  styleUrl: './time-strip-row.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TimeStripRow {
  readonly track = input.required<TimeStripTrack>();
  readonly bounds = input.required<TimelineBounds>();
  readonly selectedEventId = input<string | null>(null);
  readonly restricted = input<boolean>(false);

  readonly heightChange = output<number>();
  readonly selectedEventIdChange = output<string>();

  currentHeight(): number {
    return this.track().heightPx ?? 64;
  }

  onResizeKeydown(event: KeyboardEvent): void {
    if (this.restricted()) return;
    let delta = 0;
    if (event.key === 'ArrowDown') delta = STEP_PX;
    else if (event.key === 'ArrowUp') delta = -STEP_PX;
    if (delta === 0) return;
    event.preventDefault();
    const next = Math.max(MIN_ROW_PX, Math.min(MAX_ROW_PX, this.currentHeight() + delta));
    this.heightChange.emit(next);
  }
}
