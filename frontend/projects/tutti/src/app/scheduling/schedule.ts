import { HttpErrorResponse } from '@angular/common/http';
import { cadence } from '../workflows/interval';

export const schedulesUrl = '/api/schedules';

export function scheduleFailure(error: unknown): string {
  if (error instanceof HttpErrorResponse && error.status === 400 && error.error?.title)
    return error.error.title;
  return 'Couldn’t save the schedule. Check Schedules before retrying.';
}

/** Work that starts later, as the node lists it. */
export interface ScheduleSummary {
  id: string;
  kind: 'job' | 'workflow';
  title: string;
  nextAt: string;
  everySeconds?: number;
  weeklyZone?: string;
  monthlyZone?: string;
  monthlyRule?: 'day' | 'weekday';
  lastId?: string;
}

export function ordinalLabel(n: number): string {
  const s = ['th', 'st', 'nd', 'rd'];
  const v = n % 100;
  return n + (s[(v - 20) % 10] || s[v] || s[0]);
}

export function recurrence(item: ScheduleSummary): string {
  if (item.monthlyZone && item.monthlyRule) {
    const dt = new Date(item.nextAt);
    if (item.monthlyRule === 'day') {
      const day = Number(dt.toLocaleDateString('en', { day: 'numeric', timeZone: item.monthlyZone }));
      return `Monthly on the ${ordinalLabel(day)} · ${item.monthlyZone}`;
    }
    const weekday = dt.toLocaleDateString('en', { weekday: 'long', timeZone: item.monthlyZone });
    const day = Number(dt.toLocaleDateString('en', { day: 'numeric', timeZone: item.monthlyZone }));
    const ord = ['first', 'second', 'third', 'fourth', 'fifth'][Math.floor((day - 1) / 7)] ?? 'last';
    return `Monthly on the ${ord} ${weekday} · ${item.monthlyZone}`;
  }
  if (item.weeklyZone) {
    const weekday = new Date(item.nextAt).toLocaleDateString('en', {
      weekday: 'long',
      timeZone: item.weeklyZone,
    });
    return 'Weekly on ' + weekday + ' · ' + item.weeklyZone;
  }
  return item.everySeconds === 3600
    ? 'Hourly'
    : item.everySeconds
      ? cadence(item.everySeconds)
      : 'Once';
}
