import { HttpClient, httpResource } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  linkedSignal,
  model,
  output,
  signal,
} from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
  Button,
  Checkbox,
  Dialog,
  DialogFooter,
  FormField,
  InlineMessage,
  Skeleton,
  Textarea,
  causeLabel,
} from '@tutti/components';

interface ResumeStep {
  jobId: string;
  title: string;
  prompt: string;
  state: 'failed' | 'cancelled';
  cause?: string;
  summary?: string;
}

/** What stopped a run (GET /api/workflows/{id}/resume). */
interface ResumePlan {
  steps: ResumeStep[];
  blocked: { title: string; by: string[] }[];
}

interface Choice extends ResumeStep {
  chosen: boolean;
  edited: string;
  reason: string;
}

/** Runs failed steps of a run again, with a chance to change their prompts (L2-275). */
@Component({
  selector: 'app-workflow-resume-dialog',
  imports: [Button, Checkbox, Dialog, DialogFooter, FormField, InlineMessage, Skeleton, Textarea],
  templateUrl: './workflow-resume-dialog.html',
  styleUrl: './workflow-resume-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowResumeDialog {
  private readonly http = inject(HttpClient);
  readonly runId = input.required<string>();
  readonly open = model(false);
  /** The run goes on, or somebody else already resumed it. */
  readonly resumed = output<void>();

  private readonly url = computed(() => `/api/workflows/${encodeURIComponent(this.runId())}/resume`);
  protected readonly plan = httpResource<ResumePlan>(() => (this.open() ? this.url() : undefined));
  protected readonly steps = linkedSignal<Choice[]>(() =>
    (this.plan.hasValue() ? this.plan.value().steps : []).map((step) => ({
      ...step,
      chosen: step.state === 'failed',
      edited: step.prompt,
      reason:
        step.state === 'cancelled'
          ? 'You cancelled this step'
          : [causeLabel(step.cause ?? 'unknown'), step.summary].filter(Boolean).join('. '),
    })),
  );
  protected readonly busy = signal(false);
  protected readonly failed = signal(false);
  private readonly chosen = computed(() => this.steps().filter((s) => s.chosen));
  protected readonly ready = computed(
    () => this.chosen().length > 0 && this.chosen().every((s) => s.edited.trim()),
  );
  /** The steps that run again because of the choice. */
  protected readonly restored = computed(() => {
    const ids = new Set(this.chosen().map((s) => s.jobId));
    const count = this.plan.hasValue()
      ? this.plan.value().blocked.filter((b) => b.by.length && b.by.every((id) => ids.has(id))).length
      : 0;
    if (!count) return '';
    return count === 1
      ? '1 step cancelled because of these will run again.'
      : `${count} steps cancelled because of these will run again.`;
  });

  protected change(jobId: string, change: Partial<Choice>): void {
    this.steps.update((steps) => steps.map((s) => (s.jobId === jobId ? { ...s, ...change } : s)));
  }

  protected close(): void {
    if (this.busy()) return;
    this.failed.set(false);
    this.open.set(false);
  }

  protected async resume(): Promise<void> {
    if (this.busy() || !this.ready()) return;
    this.busy.set(true);
    this.failed.set(false);
    const steps = this.chosen().map((s) => ({
      jobId: s.jobId,
      ...(s.edited === s.prompt ? {} : { prompt: s.edited }),
    }));
    try {
      await firstValueFrom(this.http.post(this.url(), { steps }));
      this.open.set(false);
      this.resumed.emit();
    } catch {
      this.failed.set(true);
    } finally {
      this.busy.set(false);
    }
  }
}
