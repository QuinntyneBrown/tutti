import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { Button, Dialog, DialogFooter, Icon, TextField, ToastService } from '@tutti/components';
import { firstValueFrom } from 'rxjs';
import { modelTierLabel } from '../../core/model-tiers';
import { NewJobDialogState } from '../../core/new-job-dialog-state';
import { parameterGroups, type ParameterLaunch } from '../../workflows/parameters';
import { WorkflowParameterDialog } from '../../workflows/workflow-parameter-dialog/workflow-parameter-dialog';
import {
  jobTemplatesUrl,
  templatedJobUrl,
  toVirtualCard,
  type JobTemplate,
  type JobTemplateSummary,
} from '../job-template';
import { JobTemplateFiles } from '../job-template-files';

/**
 * Job templates dialog beside Schedules in Jobs (L2-316): search, open as editable draft in New job,
 * quick-run (opening WorkflowParameterDialog if parameterized), upload/download .job.json and delete with
 * optimistic revision safety.
 */
@Component({
  selector: 'app-job-templates-dialog',
  imports: [Button, Dialog, DialogFooter, Icon, TextField, WorkflowParameterDialog],
  templateUrl: './job-templates-dialog.html',
  styleUrl: './job-templates-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class JobTemplatesDialog {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private readonly http = inject(HttpClient);
  private readonly destroy = inject(DestroyRef);
  private readonly router = inject(Router);
  private readonly toasts = inject(ToastService);
  private readonly newJob = inject(NewJobDialogState);
  protected readonly files = inject(JobTemplateFiles);

  protected readonly open = signal(false);
  protected readonly entries = signal<JobTemplateSummary[]>([]);
  protected readonly search = signal('');
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);
  protected readonly actionError = signal('');
  protected readonly workingId = signal('');
  protected readonly confirming = signal('');
  protected readonly deleting = signal(false);
  protected readonly deleteError = signal('');
  protected readonly deleted = signal(false);

  protected readonly running = signal<JobTemplate | null>(null);
  protected readonly submittingRun = signal(false);
  protected readonly runError = signal('');
  protected readonly virtualCard = computed(() => {
    const def = this.running()?.definition;
    return def ? [toVirtualCard(def.title, def.prompt)] : [];
  });
  protected readonly groups = computed(() => {
    const def = this.running()?.definition;
    return def?.parameters?.length ? parameterGroups(def.parameters, this.virtualCard(), 'Job') : [];
  });

  protected readonly filtered = computed(() => {
    const q = this.search().trim().toLowerCase();
    return q ? this.entries().filter((t) => t.title.toLowerCase().includes(q)) : this.entries();
  });

  protected readonly tierLabel = modelTierLabel;

  private focus(selector: string): void {
    afterNextRender(
      () => {
        if (this.open()) this.host.nativeElement.querySelector<HTMLElement>(selector)?.focus();
      },
      { injector: this.injector },
    );
  }

  protected load(): void {
    this.open.set(true);
    if (this.loading() || this.deleting()) return;
    this.confirming.set('');
    this.deleted.set(false);
    this.deleteError.set('');
    this.actionError.set('');
    this.files.error.set('');
    this.failed.set(false);
    this.loading.set(true);
    this.http
      .get<JobTemplateSummary[]>(jobTemplatesUrl)
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: (entries) => {
          this.entries.set(entries);
          this.loading.set(false);
          this.focus('[data-refresh]');
        },
        error: () => {
          this.failed.set(true);
          this.loading.set(false);
          this.focus('[data-refresh]');
        },
      });
  }

  protected meta(item: JobTemplateSummary): string {
    const params = item.parameterCount
      ? `${item.parameterCount} ${item.parameterCount === 1 ? 'parameter' : 'parameters'}`
      : 'No parameters';
    const parts = [params];
    if (item.modelTier) parts.push(modelTierLabel(item.modelTier));
    if (item.localOnly) parts.push('Locally');
    else if (item.targetComputer) parts.push(item.targetComputer.name);
    else if (item.externalOnly) parts.push('Externally');
    return parts.join(' · ');
  }

  protected openInEditor(item: JobTemplateSummary): void {
    if (this.deleting()) return;
    this.open.set(false);
    void this.router.navigate(['/jobs/editor', item.id]);
  }

  protected async openDraft(item: JobTemplateSummary): Promise<void> {
    if (this.workingId()) return;
    this.actionError.set('');
    this.workingId.set(item.id);
    try {
      const template = await firstValueFrom(this.http.get<JobTemplate>(`${jobTemplatesUrl}/${encodeURIComponent(item.id)}`));
      if (this.destroy.destroyed) return;
      this.open.set(false);
      this.newJob.openTemplate(template);
    } catch {
      this.actionError.set(`Couldn’t open “${item.title}”. Try again.`);
    } finally {
      this.workingId.set('');
    }
  }

  protected async quickRun(item: JobTemplateSummary): Promise<void> {
    if (this.workingId() || this.submittingRun()) return;
    this.actionError.set('');
    this.runError.set('');
    this.workingId.set(item.id);
    try {
      const template = await firstValueFrom(this.http.get<JobTemplate>(`${jobTemplatesUrl}/${encodeURIComponent(item.id)}`));
      if (this.destroy.destroyed) return;
      if (template.definition.parameters?.length) {
        this.running.set(template);
      } else {
        await this.submitRun(template);
      }
    } catch {
      this.actionError.set(`Couldn’t open “${item.title}”. Try again.`);
    } finally {
      this.workingId.set('');
    }
  }

  protected async submitRun(template = this.running(), launch?: ParameterLaunch): Promise<void> {
    if (!template || this.submittingRun()) return;
    this.submittingRun.set(true);
    this.runError.set('');
    try {
      const result = await firstValueFrom(
        this.http.post<{ jobId: string; deduplicated: boolean }>(templatedJobUrl, {
          definition: template.definition,
          templateId: template.id,
          ...(launch ? { values: launch.values } : {}),
        }),
      );
      if (this.destroy.destroyed) return;
      this.running.set(null);
      this.open.set(false);
      this.toasts.show({
        tone: 'success',
        title: result.deduplicated ? 'Already queued - showing existing job' : 'Job queued',
        text: `“${template.definition.title}”`,
        action: 'View job',
        onAction: () => void this.router.navigate(['/jobs', result.jobId]),
      });
    } catch (err) {
      const message = err instanceof HttpErrorResponse && err.status === 400 ? err.error?.title : undefined;
      const text = message || 'Couldn’t queue the job. Try again.';
      if (launch) this.runError.set(text);
      else this.actionError.set(text);
    } finally {
      this.submittingRun.set(false);
    }
  }

  protected async upload(input: HTMLInputElement): Promise<void> {
    const def = await this.files.upload(input);
    if (!def || this.destroy.destroyed) return;
    this.open.set(false);
    this.newJob.openUploaded(def);
  }

  protected confirm(id: string): void {
    const previous = this.confirming();
    this.confirming.set(id);
    this.deleteError.set('');
    this.deleted.set(false);
    this.focus(id ? '[data-keep]' : `[data-delete="${previous}"]`);
  }

  protected remove(item: JobTemplateSummary): void {
    if (this.deleting() || item.id !== this.confirming()) return;
    this.deleting.set(true);
    this.deleteError.set('');
    this.http
      .delete(`${jobTemplatesUrl}/${encodeURIComponent(item.id)}`, { params: { revision: item.revision } })
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: () => {
          this.entries.update((rows) => rows.filter((row) => row.id !== item.id));
          this.confirming.set('');
          this.deleting.set(false);
          this.deleted.set(true);
          this.focus('[data-refresh]');
        },
        error: (err: HttpErrorResponse) => {
          this.deleting.set(false);
          if (err.status === 409) {
            this.deleteError.set('This template changed. Refreshing the list.');
            this.load();
          } else {
            this.deleteError.set('Couldn’t delete this template. Try again.');
            this.focus('[data-keep]');
          }
        },
      });
  }
}
