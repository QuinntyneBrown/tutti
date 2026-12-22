import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import {
  TimelineBounds,
  TimelineEvent,
  clampEventSpan,
} from '../timeline/timeline-model';

@Component({
  selector: 'tutti-event-track-view',
  standalone: true,
  templateUrl: './event-track-view.html',
  styleUrl: './event-track-view.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EventTrackView {
  readonly bounds = input.required<TimelineBounds>();
  readonly events = input<readonly TimelineEvent[]>([]);
  readonly selectedEventId = input<string | null>(null);
  readonly restricted = input<boolean>(false);

  readonly selectedEventIdChange = output<string>();

  readonly positionedEvents = computed(() => {
    const b = this.bounds();
    return this.events()
      .map((ev) => ({ ev, span: clampEventSpan(ev, b) }))
      .filter((item) => item.span.visible);
  });

  select(id: string): void {
    this.selectedEventIdChange.emit(id);
  }
}
