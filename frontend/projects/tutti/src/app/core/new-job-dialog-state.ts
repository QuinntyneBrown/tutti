import { Injectable, inject, signal } from '@angular/core';
import type { JobTemplate, JobTemplateDefinition } from '../jobs/job-template';
import { isModelTier } from './model-tiers';
import { JobDraftStore } from './job-draft-store';

/** Whether the New job dialog is open; the header, empty Jobs panel and Templates dialog open it (L2-037, L2-316). */
@Injectable({ providedIn: 'root' })
export class NewJobDialogState {
  private readonly draft = inject(JobDraftStore);
  readonly opened = signal(false);

  open(): void {
    this.opened.set(true);
  }

  openTemplate(template: JobTemplate): void {
    this.loadDefinition(template.definition, {
      templateId: template.id,
      templateRevision: template.revision,
      imported: false,
    });
    this.opened.set(true);
  }

  openUploaded(definition: JobTemplateDefinition): void {
    this.loadDefinition(definition, {
      templateId: null,
      templateRevision: null,
      imported: true,
    });
    this.opened.set(true);
  }

  private loadDefinition(
    def: JobTemplateDefinition,
    meta: { templateId: string | null; templateRevision: number | null; imported: boolean },
  ): void {
    this.draft.update({
      title: def.title ?? '',
      prompt: def.prompt ?? '',
      modelTier: isModelTier(def.modelTier) ? def.modelTier : '',
      repositoryUrl: def.repository?.url ?? '',
      repositoryRef: def.repository?.ref ?? 'main',
      priority: def.priority ?? 'normal',
      capabilities: [...(def.requiredCapabilities ?? [])],
      dependsOn: [],
      maxAttempts: def.maxAttempts ?? 3,
      pushBranch: def.pushBranch ?? false,
      targetComputer: def.targetComputer,
      localOnly: !!def.localOnly,
      externalOnly: !def.localOnly && !!def.externalOnly,
      parameters: def.parameters ? def.parameters.map((p) => ({ ...p, ...(p.wizard ? { wizard: { ...p.wizard } } : {}) })) : [],
      ...meta,
    });
  }
}
