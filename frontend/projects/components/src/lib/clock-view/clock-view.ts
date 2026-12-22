import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { TimeSource, pad, reading } from '../time-source';

@Component({
  selector: 'tutti-clock-view',
  templateUrl: './clock-view.html',
  styleUrl: './clock-view.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ClockView {
  readonly source = input.required<TimeSource>();
  readonly label = input('Studio clock');
  readonly zone = input<'UTC' | 'local'>('UTC');
  readonly hourFormat = input<12 | 24>(24);
  readonly showSeconds = input(true);
  private readonly now = reading(this.source);

  protected readonly display = computed(() => {
    const date = new Date(this.now());
    const utc = this.zone() === 'UTC';
    const hours = utc ? date.getUTCHours() : date.getHours();
    const twelve = this.hourFormat() === 12;
    const parts = [
      twelve ? hours % 12 || 12 : hours,
      utc ? date.getUTCMinutes() : date.getMinutes(),
    ];
    if (this.showSeconds()) parts.push(date.getSeconds());
    const suffix = twelve ? (hours < 12 ? ' AM' : ' PM') : '';
    return parts.map(pad).join(':') + suffix + ' ' + this.zone();
  });
}
