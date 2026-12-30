import type { TargetComputer } from './execution-placement';
import { Injectable, computed, signal } from '@angular/core';
import type { WorkflowParameter } from '../workflows/workflow';
import type { ModelTier } from './model-tiers';

export interface JobDraftValue {
  title: string;
  prompt: string;
  modelTier: ModelTier | '';
  repositoryUrl: string;
  repositoryRef: string;
  priority: string;
  capabilities: string[];
  /** Job IDs this job runs after (L2-032). */
  dependsOn: string[];
  maxAttempts: number;
  pushBranch: boolean;
  localOnly: boolean;
  externalOnly: boolean;
  /** null while choosing a peer, undefined for other placements. */
  targetComputer?: TargetComputer | null;
  /** Optional parameter definitions for a templated job (L2-316). */
  parameters: WorkflowParameter[];
  templateId: string | null;
  templateRevision: number | null;
  imported: boolean;
}

const EMPTY: JobDraftValue = {
  title: '',
  prompt: '',
  modelTier: '',
  repositoryUrl: '',
  repositoryRef: 'main',
  priority: 'normal',
  capabilities: [],
  dependsOn: [],
  maxAttempts: 3,
  pushBranch: true,
  localOnly: false,
  externalOnly: false,
  parameters: [],
  templateId: null,
  templateRevision: null,
  imported: false,
};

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
