import { HttpClient, HttpErrorResponse, httpResource } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
  untracked,
} from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Button, InlineMessage, formatSpan } from '@tutti/components';
import { agentName } from '../../core/job-view';
import { validLimits, type WorkflowLimits } from '../workflow';
import { WorkflowLimitFields } from '../workflow-limit-fields/workflow-limit-fields';

type LimitName = 'elapsed' | 'agent' | 'attempts' | 'usage';

/** GET /api/workflows/{id}/limits */
export interface WorkflowBudget {
  limits?: WorkflowLimits | null;
  elapsedMs: number;
  agentMs: number;
  attempts: number;
  /** Null when no agent reported any. */
  usageUsd?: number | null;
  unreported: string[];
  near: LimitName[];
  reached: LimitName[];
  held: number;
}

const usd = (n: number) => `$${n.toFixed(2)}`;

/** What a run has used of its limits, and what to do when one is reached (L2-282). */
@Component({
  selector: 'app-workflow-limits',
  imports: [Button, InlineMessage, WorkflowLimitFields],
  templateUrl: './workflow-limits.html',
  styleUrl: './workflow-limits.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowLimitsPanel {
  readonly runId = input.required<string>();
  /** Changes whenever the run was read again. */
  readonly revision = input<unknown>();
  /** Whether the run is still going, so its limits can change. */
  readonly active = input(true);
  readonly changed = output<void>();
  private readonly http = inject(HttpClient);
  private readonly budget = httpResource<WorkflowBudget>(() => this.url('limits'));
  protected readonly state = computed(() =>
    this.budget.hasValue() ? this.budget.value() : undefined,
  );
  protected readonly draft = signal<WorkflowLimits | undefined>(undefined);
  protected readonly editing = signal(false);
  protected readonly busy = signal<'' | 'save' | 'stop'>('');
  protected readonly error = signal('');
  protected readonly valid = computed(() => validLimits(this.draft()));

  protected readonly rows = computed(() => {
    const s = this.state();
    if (!s) return [];
    const l = s.limits ?? {};
    const silent = s.unreported.map(agentName).join(' and ');
    const usage = s.usageUsd == null ? 'Unavailable' : usd(s.usageUsd);
    return [
      { name: 'elapsed', label: 'Elapsed time', used: formatSpan(s.elapsedMs), most: hours(l.elapsedHours), note: '' },
      { name: 'agent', label: 'Agent time', used: formatSpan(s.agentMs), most: hours(l.agentHours), note: '' },
      { name: 'attempts', label: 'Attempts', used: `${s.attempts}`, most: l.attempts ? `${l.attempts}` : '', note: '' },
      {
        name: 'usage',
        label: 'Reported usage',
        used: usage,
        most: l.usageUsd ? usd(l.usageUsd) : '',
        note: silent && `Not all of ${silent}’s usage was reported, so the total is higher.`,
      },
    ].filter((row) => row.most);
  });
  protected readonly near = computed(() => this.about(this.state()?.near));
  protected readonly reached = computed(() => this.about(this.state()?.reached)[0]);

  constructor() {
    let first = true;
    effect(() => {
      this.revision();
      if (!first) untracked(() => this.budget.reload());
      first = false;
    });
  }

  protected edit(): void {
    this.draft.set(this.state()?.limits ?? undefined);
    this.error.set('');
    this.editing.set(true);
  }

  protected save(): Promise<void> {
    return this.send('save', 'limits', this.draft() ?? {}, 'Couldn’t change the limits.');
  }

  protected stop(): Promise<void> {
    return this.send('stop', 'stop', null, 'Couldn’t stop the run.');
  }

  private about(names: LimitName[] = []) {
    return this.rows().filter((row) => names.includes(row.name as LimitName));
  }

  private url(path: string): string {
    return `/api/workflows/${encodeURIComponent(this.runId())}/${path}`;
  }

  private async send(busy: 'save' | 'stop', path: string, body: unknown, failed: string): Promise<void> {
    if (this.busy()) return;
    this.busy.set(busy);
    this.error.set('');
    try {
      await firstValueFrom(this.http.post(this.url(path), body));
      this.editing.set(false);
      this.budget.reload();
      this.changed.emit();
    } catch (error) {
      const title = error instanceof HttpErrorResponse ? error.error?.title : '';
      this.error.set(title || failed);
    } finally {
      this.busy.set('');
    }
  }
}

function hours(n?: number): string {
  return n ? `${n} h` : '';
}
