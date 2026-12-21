import { ChangeDetectionStrategy, Component, computed, input, signal } from '@angular/core';
import { FormField, Select, Switch, TextField } from '@tutti/components';

@Component({
  imports: [FormField, Select, Switch, TextField],
  selector: 'app-schedule-fields',
  styleUrl: './schedule-fields.scss',
  templateUrl: './schedule-fields.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ScheduleFields {
  readonly busy = input(false);
  readonly conflict = input('');
  readonly enabled = signal(false);
  protected readonly date = signal('');
  protected readonly time = signal('');
  protected readonly repeat = signal('Once');
  protected readonly options = ['Once', 'Hourly', 'Weekly'].map((value) => ({ value }));
  protected readonly zone = Intl.DateTimeFormat().resolvedOptions().timeZone;
  protected readonly error = signal('');
  protected readonly weekday = computed(() =>
    this.date()
      ? new Date(this.date() + 'T12:00').toLocaleDateString('en', { weekday: 'long' })
      : '',
  );

  // Undefined preserves immediate submission. Null blocks an invalid schedule.
  timing() {
    if (!this.enabled()) return undefined;
    const wallTime = this.date() + 'T' + this.time();
    const start = new Date(wallTime);
    const [hour, minute] = this.time().split(':').map(Number);
    // A spring-forward gap silently rolls into the next hour in JS.
    if (this.conflict()) return null;
    if (
      !this.date() ||
      !this.time() ||
      !(start.getTime() > Date.now()) ||
      start.getFullYear() > 9999 ||
      start.getHours() !== hour ||
      start.getMinutes() !== minute ||
      start.getDate() !== Number(this.date().slice(-2))
    ) {
      this.error.set('Choose a future date and time in your time zone.');
      return null;
    }
    this.error.set('');
    return {
      startAt: start.toISOString(),
      ...(this.repeat() === 'Hourly' && { everySeconds: 3600 }),
      ...(this.repeat() === 'Weekly' && { weeklyZone: this.zone }),
    };
  }
}
