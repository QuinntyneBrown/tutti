import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal, viewChild } from '@angular/core';
import { Router } from '@angular/router';
import { Button, Dictate, Icon, InlineMessage, SegmentedControl, Textarea, TouchCard, type SegmentedValue } from '@tutti/components';
import { firstValueFrom } from 'rxjs';
import type { JobDetail } from '../../core/job-detail-store';
import { JobMetadataGenerator, localMetadata } from '../../core/job-metadata-generator';
import { JobsStore, type JobSummary } from '../../core/jobs-store';
import { MODEL_TIER_OPTIONS, isModelTier } from '../../core/model-tiers';
import { TabletDraft } from '../tablet-draft';
import { repositoryTile, repositoryTiles } from '../tablet-view';

const MOST_AGAIN = 4;

/** Say or type what to do, choose where, and start it. The title comes from the text (L2-300). */
@Component({
  selector: 'app-tablet-new-job',
  imports: [Button, Dictate, Icon, InlineMessage, SegmentedControl, Textarea, TouchCard],
  templateUrl: './tablet-new-job.html',
  styleUrl: './tablet-new-job.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TabletNewJob {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly destroy = inject(DestroyRef);
  private readonly metadata = inject(JobMetadataGenerator);
  private readonly jobs = inject(JobsStore);
  private readonly dictate = viewChild.required(Dictate);
  private readonly text = viewChild.required(Textarea);
  protected readonly draft = inject(TabletDraft);

  protected readonly busy = signal(false);
  protected readonly missing = signal(false);
  protected readonly failed = signal('');
  protected readonly copying = signal('');
  protected readonly copyFailed = signal(false);
  /** The text before the owner began to speak. */
  private before = '';
  /** Words that arrive after the text was sent or replaced belong to nobody. */
  private listening = false;

  private readonly recent = computed(() =>
    [...this.jobs.items()].sort((a, b) => Date.parse(b.createdAt) - Date.parse(a.createdAt)),
  );
  private readonly tiles = computed(() => repositoryTiles(this.recent(), this.draft.repository()));
  protected readonly repositories = computed(() => [
    { value: '', label: 'No repository' },
    ...this.tiles().map(({ key, label }) => ({ value: key, label })),
  ]);
  protected readonly tiers = MODEL_TIER_OPTIONS;
  protected readonly chosen = computed(() => this.draft.repository()?.key ?? '');
  /** Jobs that ended. Those that must stay on one computer are left to the full form, which can say so. */
  protected readonly again = computed(() => {
    const titles = new Set<string>();
    return this.recent()
      .filter((job) => job.completedAt && !job.localOnly && !titles.has(job.title) && titles.add(job.title))
      .slice(0, MOST_AGAIN)
      .map((job) => ({ job, detail: job.repository ? repositoryTile(job.repository).label : 'No repository' }));
  });

  protected write(prompt: string): void {
    this.draft.prompt.set(prompt);
    if (prompt.trim()) this.missing.set(false);
  }

  protected listen(): void {
    this.before = this.draft.prompt().trimEnd();
    this.listening = true;
  }

  protected hear(said: string): void {
    if (this.listening) this.write([this.before, said].filter(Boolean).join(' '));
  }

  private stopListening(): void {
    this.listening = false;
    this.dictate().stop();
  }

  protected choose(key: SegmentedValue | null): void {
    this.draft.repository.set(this.tiles().find((tile) => tile.key === key) ?? null);
  }

  protected chooseTier(value: SegmentedValue | null): void {
    const raw = value == null ? '' : String(value);
    this.draft.modelTier.set(isModelTier(raw) ? raw : '');
  }

  protected async copy(job: JobSummary): Promise<void> {
    if (this.busy() || this.copying()) return;
    this.stopListening();
    this.copying.set(job.jobId);
    this.copyFailed.set(false);
    try {
      const { draft } = await firstValueFrom(this.http.get<JobDetail>(`/api/jobs/${encodeURIComponent(job.jobId)}`));
      this.write(draft.prompt);
      this.draft.modelTier.set(isModelTier(draft.modelTier) ? draft.modelTier : '');
      this.draft.repository.set(draft.repository ? repositoryTile(draft.repository) : null);
      if (!this.destroy.destroyed) this.text().focus();
    } catch {
      this.copyFailed.set(true);
    } finally {
      this.copying.set('');
    }
  }

  protected async start(): Promise<void> {
    if (this.busy()) return;
    this.stopListening();
    const prompt = this.draft.prompt().trim();
    this.failed.set('');
    this.missing.set(!prompt);
    if (!prompt) {
      this.text().focus();
      return;
    }
    this.busy.set(true);
    const repository = this.draft.repository();
    const modelTier = this.draft.modelTier();
    try {
      const { title } = { ...localMetadata(prompt), ...(await this.metadata.generate(prompt)) };
      const { jobId } = await firstValueFrom(
        this.http.post<{ jobId: string }>('/api/jobs', {
          title,
          prompt,
          priority: 'normal',
          ...(modelTier && { modelTier }),
          ...(repository && { repository: { url: repository.url, ...(repository.ref && { ref: repository.ref }) } }),
          requiredCapabilities: [],
          maxAttempts: 3,
          pushBranch: !!repository,
        }),
      );
      this.draft.reset();
      if (!this.destroy.destroyed) await this.router.navigate(['/tablet/jobs', jobId]);
    } catch (error) {
      this.failed.set(reasonOf(error));
    } finally {
      this.busy.set(false);
    }
  }
}

/** What the node says is wrong with the job, or that it didn't answer. */
function reasonOf(error: unknown): string {
  const body = error instanceof HttpErrorResponse && error.status === 400 ? error.error : null;
  const messages = Object.values((body?.errors ?? {}) as Record<string, string[] | string>).flat();
  return messages.join(' ') || body?.title || 'Tutti on this computer didn’t answer. Your text is still here. Try again.';
}
