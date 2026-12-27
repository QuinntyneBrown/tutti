import { HttpClient, HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { DOCUMENT, Injectable, InjectionToken, inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RealtimeEvents } from './realtime-events';

export const RELOAD_PAGE = new InjectionToken<() => void>('RELOAD_PAGE', {
  providedIn: 'root',
  factory: () => {
    const { location } = inject(DOCUMENT);
    return () => location.reload();
  },
});

/** L2-304 AC5: the node no longer knows this tablet. Loaded again, the page asks for a code. */
export const unpairedInterceptor: HttpInterceptorFn = (request, next) => {
  const reload = inject(RELOAD_PAGE);
  return next(request).pipe(
    catchError((error: unknown) => {
      if (error instanceof HttpErrorResponse && error.status === 401) reload();
      return throwError(() => error);
    }),
  );
};

/**
 * On a paired tablet (L2-304). The node ends the event stream of a tablet that is removed, but a stream doesn't say
 * why it ended. A request does: it answers 401 then.
 */
@Injectable({ providedIn: 'root' })
export class PairedTablet {
  constructor() {
    const http = inject(HttpClient);
    inject(RealtimeEvents)
      .lost.pipe(takeUntilDestroyed())
      .subscribe(() => http.get('/api/session').subscribe({ error: () => undefined }));
  }
}
