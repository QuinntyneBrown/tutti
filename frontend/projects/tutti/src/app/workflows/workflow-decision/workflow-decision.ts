import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
  untracked,
} from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
  Button,
  Checkbox,
  FormField,
  Icon,
  InlineMessage,
  RadioGroup,
  Skeleton,
  Textarea,
} from '@tutti/components';
import type { DecisionFileRef, WorkflowDecision as Decision } from '../workflow';

type Answer = string | string[] | DecisionFileRef[];
interface FileGroup {
  jobId: string;
  cardId: number;
  title: string;
  files: { id: string; name: string; size: number }[];
}
interface Form {
  status: string;
  round: number;
  files: FileGroup[];
  draft?: { answers?: Record<string, Answer>; reason?: string } | null;
}

const IMAGE = /\.(png|jpe?g|gif|webp)$/i;
const SAVE_AFTER = 600;

/** Approve, answer or decline at a pause (L2-286). What the owner enters is kept on the node as they go. */
@Component({
  selector: 'app-workflow-decision',
  imports: [Button, Checkbox, FormField, Icon, InlineMessage, RadioGroup, Skeleton, Textarea],
  templateUrl: './workflow-decision.html',
  styleUrl: './workflow-decision.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowDecision {
  private readonly http = inject(HttpClient);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  readonly runId = input.required<string>();
  readonly cardId = input.required<number>();
  readonly round = input.required<number>();
  readonly decision = input.required<Decision>();
  /** The title of the step that declined work goes back to. */
  readonly backTitle = input('');
  readonly changed = output<void>();

  private readonly base = computed(() => `/api/workflows/${this.runId()}/pauses/${this.cardId()}`);
  protected readonly form = signal<Form | undefined>(undefined);
  protected readonly unavailable = signal(false);
  protected readonly answers = signal<Record<string, Answer>>({});
  protected readonly reason = signal('');
  protected readonly declining = signal(false);
  protected readonly errors = signal<Record<string, string>>({});
  protected readonly failed = signal('');
  protected readonly busy = signal(false);
  protected readonly broken = signal(new Set<string>());
  private timer?: ReturnType<typeof setTimeout>;

  protected readonly sendsBack = computed(() => {
    const { backTo, rounds } = this.decision();
    return !!backTo && this.round() < (rounds ?? 0);
  });
  protected readonly declineHelp = computed(() => {
    const { backTo, rounds } = this.decision();
    if (this.sendsBack())
      return `Goes back to step ${backTo}, ${this.backTitle()}, with your reason. Round ${this.round() + 1} of ${rounds}.`;
    return backTo
      ? `All ${rounds} rounds are used. The steps after this one will not run.`
      : 'The steps after this one will not run.';
  });
  protected readonly files = computed(() =>
    (this.form()?.files ?? []).flatMap((group) =>
      group.files.map((file) => ({
        ref: { jobId: group.jobId, artifactId: file.id },
        key: group.jobId + '/' + file.id,
        name: file.name,
        step: group.title,
        preview: IMAGE.test(file.name)
          ? `/api/workflows/${this.runId()}/artifacts/${group.jobId}/${file.id}/preview`
          : '',
      })),
    ),
  );

  constructor() {
    effect(() => {
      this.base();
      this.round();
      untracked(() => void this.load());
    });
    inject(DestroyRef).onDestroy(() => this.flush());
  }

  protected async load(): Promise<void> {
    this.unavailable.set(false);
    try {
      const form = await firstValueFrom(this.http.get<Form>(this.base()));
      this.answers.set(form.draft?.answers ?? {});
      this.reason.set(form.draft?.reason ?? '');
      this.declining.set(!!form.draft?.reason);
      this.form.set(form);
    } catch {
      this.unavailable.set(true);
    }
  }

  protected text(name: string): string {
    const answer = this.answers()[name];
    return typeof answer === 'string' ? answer : '';
  }

  protected options(options: readonly string[] | undefined) {
    return (options ?? []).map((value) => ({ value, label: value }));
  }

  protected has(name: string, option: string): boolean {
    return ((this.answers()[name] as string[] | undefined) ?? []).includes(option);
  }

  protected toggle(name: string, option: string, on: boolean): void {
    const chosen = ((this.answers()[name] as string[] | undefined) ?? []).filter(
      (o) => o !== option,
    );
    this.answer(name, on ? [...chosen, option] : chosen);
  }

  protected hasFile(name: string, ref: DecisionFileRef): boolean {
    return this.chosenFiles(name).some(
      (f) => f.jobId === ref.jobId && f.artifactId === ref.artifactId,
    );
  }

  protected toggleFile(name: string, ref: DecisionFileRef, on: boolean): void {
    const chosen = this.chosenFiles(name).filter(
      (f) => f.jobId !== ref.jobId || f.artifactId !== ref.artifactId,
    );
    this.answer(name, on ? [...chosen, ref] : chosen);
  }

  private chosenFiles(name: string): DecisionFileRef[] {
    return (this.answers()[name] as DecisionFileRef[] | undefined) ?? [];
  }

  protected answer(name: string, value: Answer): void {
    this.answers.update((answers) => ({ ...answers, [name]: value }));
    this.errors.update(({ [name]: _, ...rest }) => rest);
    this.keep();
  }

  protected explain(reason: string): void {
    this.reason.set(reason);
    this.errors.update(({ reason: _, ...rest }) => rest);
    this.keep();
  }

  protected decline(on: boolean): void {
    this.declining.set(on);
    if (!on) this.explain('');
    this.focus(on ? '.decision__reason textarea' : '.decision__decline');
  }

  protected hide(key: string): void {
    this.broken.update((keys) => new Set(keys).add(key));
  }

  private keep(): void {
    clearTimeout(this.timer);
    this.timer = setTimeout(() => this.flush(), SAVE_AFTER);
  }

  private flush(): void {
    if (!this.timer) return;
    clearTimeout(this.timer);
    this.timer = undefined;
    // A lost draft is entered again; the decision itself is checked and reported.
    this.http
      .put(this.base() + '/draft', { answers: this.answers(), reason: this.reason() || undefined })
      .subscribe({ error: () => undefined });
  }

  private focus(selector: string): void {
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(selector)?.focus(), {
      injector: this.injector,
    });
  }

  protected async decide(approve: boolean): Promise<void> {
    if (this.busy()) return;
    this.busy.set(true);
    this.failed.set('');
    this.errors.set({});
    clearTimeout(this.timer);
    this.timer = undefined;
    const body = approve
      ? { round: this.round(), approve, answers: this.answers() }
      : { round: this.round(), approve, reason: this.reason() };
    try {
      await firstValueFrom(this.http.post(this.base() + '/decide', body));
      this.changed.emit();
    } catch (e) {
      const error = e as HttpErrorResponse;
      const errors =
        error.status === 400
          ? (error.error?.errors as Record<string, string[]> | undefined)
          : undefined;
      if (errors) {
        this.errors.set(
          Object.fromEntries(Object.entries(errors).map(([name, messages]) => [name, messages[0]])),
        );
        this.focus('[aria-invalid="true"], .decision__question--invalid input');
      } else {
        this.failed.set(
          error.status === 409
            ? 'This was already decided. The page shows the decision.'
            : 'Couldn’t save your decision. Your answers are kept. Try again.',
        );
        if ([404, 409].includes(error.status)) this.changed.emit();
        this.keep();
      }
    } finally {
      this.busy.set(false);
    }
  }
}
