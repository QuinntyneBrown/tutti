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
  protected readonly monthlyRule = signal<'day' | 'weekday'>('day');
  protected readonly options = ['Once', 'Hourly', 'Weekly', 'Monthly'].map((value) => ({ value }));
  protected readonly monthlyOptions = computed(() => {
    const d = this.date() ? new Date(this.date() + 'T12:00') : null;
    if (!d || Number.isNaN(d.getTime())) {
      return [
        { value: 'day', label: 'By date' },
        { value: 'weekday', label: 'By weekday' },
      ];
    }
    const day = d.getDate();
    const ord = ['first', 'second', 'third', 'fourth', 'fifth'][Math.floor((day - 1) / 7)] ?? 'last';
    const wd = d.toLocaleDateString('en', { weekday: 'long' });
    const suffix = day % 100 >= 11 && day % 100 <= 13 ? 'th' : (['th', 'st', 'nd', 'rd'][day % 10] ?? 'th');
    return [
      { value: 'day', label: `On the ${day}${suffix}` },
      { value: 'weekday', label: `On the ${ord} ${wd}` },
    ];
  });
  protected readonly clampingNote = computed(() => {
    if (this.repeat() !== 'Monthly' || !this.date()) return '';
    const d = new Date(this.date() + 'T12:00');
    if (Number.isNaN(d.getTime())) return '';
    if (this.monthlyRule() === 'day' && d.getDate() >= 29)
      return 'Shorter months run on their last day.';
    if (this.monthlyRule() === 'weekday' && Math.floor((d.getDate() - 1) / 7) === 4)
      return 'Months without a fifth weekday run on the last one.';
    return '';
  });
  protected readonly nextThree = computed(() => {
    if (this.repeat() !== 'Monthly' || !this.date() || !this.time()) return [];
    const [year, month, day] = this.date().split('-').map(Number);
    const [hour, minute] = this.time().split(':').map(Number);
    if (!year || !month || !day || Number.isNaN(hour) || Number.isNaN(minute)) return [];
    const anchor = new Date(year, month - 1, day, hour, minute);
    if (Number.isNaN(anchor.getTime())) return [];
    const dow = anchor.getDay();
    const ord = Math.floor((day - 1) / 7) + 1;
    const fmt = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' });
    const out: string[] = [];
    for (let i = 0; i < 3; i++) {
      const m = new Date(year, month - 1 + i, 1);
      const dim = new Date(m.getFullYear(), m.getMonth() + 1, 0).getDate();
      let dNum: number;
      if (this.monthlyRule() === 'day') {
        dNum = Math.min(day, dim);
      } else {
        const firstDow = (dow - m.getDay() + 7) % 7 + 1;
        dNum = firstDow + (ord - 1) * 7;
        while (dNum > dim) dNum -= 7;
      }
      out.push(fmt.format(new Date(m.getFullYear(), m.getMonth(), dNum, hour, minute)));
    }
    return out;
  });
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
      ...(this.repeat() === 'Monthly' && { monthlyZone: this.zone, monthlyRule: this.monthlyRule() }),
    };
  }
}
