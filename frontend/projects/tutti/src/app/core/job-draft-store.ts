import { Injectable, computed, signal } from '@angular/core';

export interface JobDraftValue {
  kind: string;
  title: string;
  prompt: string;
  repositoryUrl: string;
  repositoryRef: string;
  priority: string;
  capabilities: string[];
  /** Job IDs this job runs after (L2-032). */
  dependsOn: string[];
  maxAttempts: number;
  pushBranch: boolean;
  localOnly: boolean;
}

const EMPTY: JobDraftValue = { kind: 'implement', title: '', prompt: '', repositoryUrl: '', repositoryRef: 'main', priority: 'normal', capabilities: [], dependsOn: [], maxAttempts: 3, pushBranch: true, localOnly: false };

/**
 * The New job dialog's unsaved draft. It is owned by the person typing: no realtime scope
 * reloads it, so a burst of job changes never overwrites a field (L2-034 AC3).
 */
@Injectable({ providedIn: 'root' })
export class JobDraftStore {
  readonly value = signal<JobDraftValue>(EMPTY);
  readonly dirty = computed(() => JSON.stringify(this.value()) !== JSON.stringify(EMPTY));

  update(change: Partial<JobDraftValue>): void {
    this.value.update((v) => ({ ...v, ...change }));
  }

  reset(): void {
    this.value.set(EMPTY);
  }
}
