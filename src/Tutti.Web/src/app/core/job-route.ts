import { DestroyRef, Injectable, inject, signal } from '@angular/core';

/**
 * The open job, kept in the URL as `?job=<id>` so a job can be linked to (L2-038). Other
 * query parameters (the job list's filters) are kept.
 */
@Injectable({ providedIn: 'root' })
export class JobRoute {
  readonly jobId = signal<string | null>(JobRoute.read());

  constructor() {
    const onPop = () => this.jobId.set(JobRoute.read());
    addEventListener('popstate', onPop);
    inject(DestroyRef).onDestroy(() => removeEventListener('popstate', onPop));
  }

  open(id: string): void {
    if (this.jobId() === id) return;
    history.pushState(null, '', JobRoute.url(id));
    this.jobId.set(id);
  }

  close(): void {
    if (this.jobId() === null) return;
    history.pushState(null, '', JobRoute.url(null));
    this.jobId.set(null);
  }

  private static read(): string | null {
    return new URLSearchParams(location.search).get('job');
  }

  private static url(id: string | null): string {
    const params = new URLSearchParams(location.search);
    if (id) params.set('job', id);
    else params.delete('job');
    const query = params.toString();
    return `${location.pathname}${query ? `?${query}` : ''}${location.hash}`;
  }
}
