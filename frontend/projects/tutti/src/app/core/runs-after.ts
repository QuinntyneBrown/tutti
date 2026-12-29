import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { DestroyRef } from '@angular/core';
import type { JobOption } from '@tutti/components';
import { JobsStore } from './jobs-store';

export type ChainLink = JobOption & { kind: 'job' | 'workflow'; direct?: boolean };
type Choice = ChainLink & { localOnly?: boolean };

/** A workflow prefix belongs only to picker values. Both API fields carry bare IDs. */
export function prerequisites(ids: readonly string[]) {
  const jobs = ids.filter(id => !id.startsWith('workflow:'));
  const runs = ids.filter(id => id.startsWith('workflow:')).map(id => id.slice(9));
  return {
    ...(jobs.length && { dependsOn: jobs }),
    ...(runs.length && { dependsOnWorkflows: runs }),
  };
}

export function dependencyError(err: HttpErrorResponse): string {
  if (err.status !== 400) return '';
  const { code, errors, title } = err.error ?? {};
  return errors?.dependsOnWorkflows?.[0] || errors?.dependsOn?.[0] ||
    (code?.includes('dependency') ? title : '') || '';
}

export function runsAfter(selected: () => readonly string[], local: () => boolean) {
  const http = inject(HttpClient);
  const destroy = inject(DestroyRef);
  const jobs = inject(JobsStore);
  const workflows = signal<Choice[]>([]);
  const choices = computed<Choice[]>(() => [
    ...jobs.items().map(j => ({
      id: j.jobId, title: j.title, status: j.status, localOnly: j.localOnly, kind: 'job' as const,
    })),
    ...workflows(),
  ]);
  const locked = computed(() => choices().some(c => c.localOnly && selected().includes(c.id)));
  const options = computed(() => choices().filter(c =>
    (!c.localOnly || local() || locked()) && !['Failed', 'Cancelled'].includes(c.status)));
  const error = signal('');
  let loading = false;
  function refresh() {
    if (loading) return;
    if (jobs.state?.() === 'idle') jobs.load();
    loading = true;
    http.get<Choice[]>('/api/workflows?active=true').pipe(takeUntilDestroyed(destroy)).subscribe({
      next: runs => {
        workflows.set(runs.map(r => ({ ...r, kind: 'workflow', id: 'workflow:' + r.id })));
        error.set('');
        loading = false;
      },
      error: () => {
        error.set('Couldn’t load workflows. Focus Runs after to retry.');
        loading = false;
      },
    });
  }
  return { options, locked, refresh, error };
}
