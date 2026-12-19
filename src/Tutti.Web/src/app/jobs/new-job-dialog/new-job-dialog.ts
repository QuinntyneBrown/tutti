import { A11yModule } from '@angular/cdk/a11y';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { AfterViewInit, ChangeDetectionStrategy, Component, ElementRef, computed, inject, output, signal } from '@angular/core';
import { JobDraftStore, JobDraftValue } from '../../core/job-draft-store';
import { Toasts } from '../../core/toasts';
import { KINDS } from '../columns';

type Field = 'title' | 'prompt' | 'repo' | 'ref' | 'caps' | 'kind' | 'priority' | 'attempts' | 'push';

interface Submitted {
  jobId: string;
  status: string;
  deduplicated: boolean;
}

const FIELD_ORDER: Field[] = ['kind', 'priority', 'title', 'prompt', 'repo', 'ref', 'caps', 'attempts', 'push'];
const LABEL: Record<Field, string> = {
  kind: 'Kind', priority: 'Priority', title: 'Title', prompt: 'Prompt', repo: 'Repository address',
  ref: 'Branch or tag', caps: 'Required capabilities', attempts: 'Attempts', push: 'Push commits',
};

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
 * New job (L2-037): the draft lives in `JobDraftStore`, so closing and reopening keeps it.
 * Title and prompt are checked here (AC2); everything else is checked by the API, whose
 * field errors are shown next to their fields (AC3).
 */
@Component({
  selector: 'app-new-job-dialog',
  imports: [A11yModule],
  templateUrl: './new-job-dialog.html',
  styleUrl: './new-job-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:keydown.escape)': 'close()' },
})
export class NewJobDialog implements AfterViewInit {
  private readonly http = inject(HttpClient);
  private readonly toasts = inject(Toasts);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  protected readonly draft = inject(JobDraftStore);

  readonly closed = output<void>();

  protected readonly kinds = KINDS;
  protected readonly priorities = ['low', 'normal', 'high'];
  protected readonly attempts = [1, 2, 3, 4, 5];
  protected readonly busy = signal(false);
  protected readonly failed = signal(false);
  protected readonly errors = signal<Partial<Record<Field, string>>>({});
  protected readonly capText = signal('');
  protected readonly summary = computed(() =>
    FIELD_ORDER.filter((f) => this.errors()[f]).map((f) => ({ field: f, label: LABEL[f], message: this.errors()[f]! })),
  );
  protected readonly v = this.draft.value;

  ngAfterViewInit(): void {
    this.focus('title');
  }

  protected set<K extends keyof JobDraftValue>(key: K, value: JobDraftValue[K]): void {
    this.draft.update({ [key]: value } as Partial<JobDraftValue>);
  }

  protected text(key: 'title' | 'prompt' | 'repositoryUrl' | 'repositoryRef', event: Event): void {
    this.set(key, (event.target as HTMLInputElement).value);
  }

  protected capInput(event: Event): void {
    this.capText.set((event.target as HTMLInputElement).value);
  }

  protected capKey(event: KeyboardEvent): void {
    if (event.key === 'Enter' || event.key === ',') {
      event.preventDefault();
      this.addCap();
    } else if (event.key === 'Backspace' && this.capText() === '' && this.v().capabilities.length) {
      this.set('capabilities', this.v().capabilities.slice(0, -1));
    }
  }

  protected addCap(): void {
    const cap = this.capText().trim();
    if (cap && !this.v().capabilities.includes(cap)) this.set('capabilities', [...this.v().capabilities, cap]);
    this.capText.set('');
    const input = this.host.nativeElement.querySelector<HTMLInputElement>('#nj-caps');
    if (input) input.value = '';
  }

  protected removeCap(cap: string): void {
    this.set('capabilities', this.v().capabilities.filter((c) => c !== cap));
  }

  protected close(): void {
    if (!this.busy()) this.closed.emit();
  }

  protected submit(event: Event): void {
    event.preventDefault();
    if (this.busy()) return;
    if (this.capText().trim()) this.addCap();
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
          link: { label: 'View job', jobId: result.jobId },
        });
        this.draft.reset();
        this.closed.emit();
      },
      error: (error: HttpErrorResponse) => {
        this.busy.set(false);
        const fieldErrors = error.status === 400 ? this.serverErrors(error.error?.errors) : {};
        if (Object.keys(fieldErrors).length) {
          this.errors.set(fieldErrors);
          this.focusFirstError();
        } else {
          this.failed.set(true);
        }
      },
    });
  }

  protected focus(field: Field): void {
    const id = field === 'kind' || field === 'priority' || field === 'attempts' ? `nj-${field}-label` : `nj-${field}`;
    const target = this.host.nativeElement.querySelector<HTMLElement>(
      id.endsWith('-label') ? `[aria-labelledby="${id}"] button` : `#${id}`,
    );
    target?.focus();
  }

  private focusFirstError(): void {
    queueMicrotask(() => {
      const first = this.summary()[0];
      if (first) this.focus(first.field);
    });
  }

  private serverErrors(raw: unknown): Partial<Record<Field, string>> {
    const out: Partial<Record<Field, string>> = {};
    if (raw && typeof raw === 'object') {
      for (const [key, messages] of Object.entries(raw as Record<string, string[]>)) {
        const field = fieldOf(key);
        if (field && !out[field]) out[field] = Array.isArray(messages) ? messages.join(' ') : String(messages);
      }
    }
    return out;
  }

  private body(value: JobDraftValue) {
    const body: Record<string, unknown> = {
      kind: value.kind,
      title: value.title.trim(),
      prompt: value.prompt,
      priority: value.priority,
    };
    if (value.repositoryUrl.trim()) {
      body['repository'] = { url: value.repositoryUrl.trim(), ...(value.repositoryRef.trim() ? { ref: value.repositoryRef.trim() } : {}) };
    }
    body['requiredCapabilities'] = value.capabilities;
    body['maxAttempts'] = value.maxAttempts;
    body['pushBranch'] = value.pushBranch;
    return body;
  }
}
