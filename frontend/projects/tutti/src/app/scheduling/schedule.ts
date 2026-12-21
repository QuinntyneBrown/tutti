import { HttpErrorResponse } from '@angular/common/http';

export const schedulesUrl = '/api/schedules';

export function scheduleFailure(error: unknown): string {
  if (error instanceof HttpErrorResponse && error.status === 400 && error.error?.title)
    return error.error.title;
  return 'Couldn’t save the schedule. Check Schedules before retrying.';
}
