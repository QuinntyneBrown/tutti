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
  lastId?: string;
}

export function recurrence(item: ScheduleSummary): string {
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
