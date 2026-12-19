import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  model,
  signal,
} from '@angular/core';
import { Router } from '@angular/router';
import {
  Button,
  Dialog,
  DialogFooter,
  Form,
  FormField,
  FormRow,
  InlineMessage,
  SegmentedControl,
  Switch,
  TagInput,
  TextField,
  Textarea,
  ToastService,
  type SegmentedValue,
} from '@tutti/components';
import { JobDraftStore, type JobDraftValue } from '../../core/job-draft-store';
import { JOB_KINDS } from '../../core/job-view';

export type Field = 'title' | 'prompt' | 'repo' | 'ref' | 'caps' | 'kind' | 'priority' | 'attempts' | 'push';

interface Submitted {
  jobId: string;
  status: string;
  deduplicated: boolean;
}

/** Maps an API error key (L2-020) to the field it belongs to. */
export function fieldOf(key: string): Field | null {
  if (key === 'title' || key === 'prompt' || key === 'kind' || key === 'priority') return key;
  if (key === 'repository' || key === 'repository.url') return 'repo';
  if (key === 'repository.ref') return 'ref';
  if (key.startsWith('requiredCapabilities')) return 'caps';
  if (key === 'maxAttempts') return 'attempts';
  if (key === 'pushBranch') return 'push';
  return null;
}

/**
 * New job (L2-037, MP New job dialog) on the library dialog and form controls. The draft lives
 * in `JobDraftStore`, so closing and reopening keeps it. Title and prompt are checked here (AC2);
 * everything else is checked by the API, whose field errors show next to their fields (AC3).
 * On 202 it closes and a toast links to the job (AC1).
 */
@Component({
  selector: 'app-new-job-dialog',
  imports: [
    Dialog,
    DialogFooter,
    Form,
    FormField,
    FormRow,
    TextField,
    Textarea,
    SegmentedControl,
    TagInput,
    Switch,
    InlineMessage,
    Button,
  ],
  templateUrl: './new-job-dialog.html',
  styleUrl: './new-job-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NewJobDialog {
  private readonly http = inject(HttpClient);
  private readonly toasts = inject(ToastService);
  private readonly router = inject(Router);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private readonly draft = inject(JobDraftStore);

  readonly open = model(false);

  protected readonly kinds = [...JOB_KINDS];
  protected readonly priorities = ['low', 'normal', 'high'];
  protected readonly attempts = [1, 2, 3, 4, 5];
  protected readonly v = this.draft.value;
  protected readonly busy = signal(false);
  protected readonly failed = signal(false);
  protected readonly errors = signal<Partial<Record<Field, string>>>({});
  protected readonly errorCount = computed(() => Object.keys(this.errors()).length);
  protected readonly errorLead = computed(() => {
    const n = this.errorCount();
    return n === 1 ? '1 field needs attention' : `${n} fields need attention`;
  });

  protected set<K extends keyof JobDraftValue>(key: K, value: JobDraftValue[K]): void {
    this.draft.update({ [key]: value } as Partial<JobDraftValue>);
  }

  protected setChoice(key: 'kind' | 'priority', value: SegmentedValue | null): void {
    if (value !== null) this.set(key, String(value));
  }

  protected setAttempts(value: SegmentedValue | null): void {
    if (value !== null) this.set('maxAttempts', Number(value));
  }

  protected cancel(): void {
    if (!this.busy()) this.open.set(false);
  }

  protected submit(): void {
    if (this.busy()) return;
    const value = this.v();
    const errors: Partial<Record<Field, string>> = {};
    if (!value.title.trim()) errors.title = 'Enter a title for the job.';
    if (!value.prompt.trim()) errors.prompt = 'Tell the agent what to do.';
    this.failed.set(false);
    this.errors.set(errors);
    if (Object.keys(errors).length) {
      this.focusFirstError();
      return;
    }

    this.busy.set(true);
    this.http.post<Submitted>('/api/jobs', this.body(value)).subscribe({
      next: (result) => {
        this.busy.set(false);
        this.toasts.show({
          tone: 'success',
          title: result.deduplicated ? 'Already queued - showing existing job' : 'Job queued',
          text: `“${value.title.trim()}”`,
          action: 'View job',
          onAction: () => void this.router.navigate(['/jobs', result.jobId]),
        });
        this.draft.reset();
        this.open.set(false);
      },
      error: (error: HttpErrorResponse) => {
        this.busy.set(false);
        const fieldErrors = error.status === 400 ? serverErrors(error.error?.errors) : {};
        if (Object.keys(fieldErrors).length) {
          this.errors.set(fieldErrors);
          this.focusFirstError();
        } else {
          this.failed.set(true);
        }
      },
    });
  }

  private focusFirstError(): void {
    afterNextRender(
      () => this.host.nativeElement.querySelector<HTMLElement>('[role="dialog"] [aria-invalid="true"]')?.focus(),
      { injector: this.injector },
    );
  }

  private body(value: JobDraftValue) {
    const body: Record<string, unknown> = {
      kind: value.kind,
      title: value.title.trim(),
      prompt: value.prompt,
      priority: value.priority,
    };
    if (value.repositoryUrl.trim()) {
      const ref = value.repositoryRef.trim();
      body['repository'] = { url: value.repositoryUrl.trim(), ...(ref ? { ref } : {}) };
    }
    body['requiredCapabilities'] = value.capabilities;
    body['maxAttempts'] = value.maxAttempts;
    body['pushBranch'] = value.pushBranch;
    return body;
  }
}

function serverErrors(raw: unknown): Partial<Record<Field, string>> {
  const out: Partial<Record<Field, string>> = {};
  if (raw && typeof raw === 'object') {
    for (const [key, messages] of Object.entries(raw as Record<string, string[]>)) {
      const field = fieldOf(key);
      if (field && !out[field]) out[field] = Array.isArray(messages) ? messages.join(' ') : String(messages);
    }
  }
  return out;
}
