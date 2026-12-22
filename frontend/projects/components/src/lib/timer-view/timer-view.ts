import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { Button } from '../button/button';
import { TimeSource, pad, reading } from '../time-source';

export type TimerAction = 'start' | 'pause' | 'restart' | 'stop';

@Component({
  selector: 'tutti-timer-view',
  imports: [Button],
  templateUrl: './timer-view.html',
  styleUrl: './timer-view.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TimerView {
  readonly source = input.required<TimeSource>();
  readonly durationMs = input<number | null>(null);
  readonly action = output<TimerAction>();
  private readonly now = reading(this.source);
  private readonly started = signal<number | null>(null);
  private readonly accumulated = signal(0);
  protected readonly status = signal<'Stopped' | 'Running' | 'Paused'>('Stopped');

  private elapsed(now: number) {
    const start = this.started();
    return this.accumulated() + (start === null ? 0 : Math.max(0, now - start));
  }

  protected readonly display = computed(() => {
    const elapsed = this.elapsed(this.now());
    const duration = this.durationMs();
    const value = duration === null ? elapsed : duration - elapsed;
    const seconds = Math.floor(Math.abs(value) / 1000);
    const parts = [Math.floor(seconds / 3600), Math.floor(seconds / 60) % 60, seconds % 60];
    return (value < 0 ? '−' : '') + parts.map(pad).join(':');
  });

  protected act(action: TimerAction) {
    const now = this.source().now();
    if (action === 'restart' || action === 'stop') this.accumulated.set(0);
    if (action === 'pause') this.accumulated.set(this.elapsed(now));
    const running = action === 'start' || action === 'restart';
    this.started.set(running ? now : null);
    this.status.set(running ? 'Running' : action === 'pause' ? 'Paused' : 'Stopped');
    this.action.emit(action);
  }
}
