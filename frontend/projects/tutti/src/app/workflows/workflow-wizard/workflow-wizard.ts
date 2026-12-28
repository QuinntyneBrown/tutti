import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  afterRenderEffect,
  computed,
  inject,
  input,
  linkedSignal,
  output,
  signal,
  viewChild,
} from '@angular/core';
import {
  Button,
  Dialog,
  DialogFooter,
  FormField,
  Icon,
  IconButton,
  Progress,
  Textarea,
} from '@tutti/components';
import { parameterUsage, resolveBindings, stepName, type ParameterLaunch } from '../parameters';
import { WorkflowTextEditor } from '../workflow-text-editor/workflow-text-editor';
import { questionLabel, wizardContext, type WizardQuestion } from '../wizard';
import { WorkflowWizardAssistant } from '../workflow-wizard-assistant/workflow-wizard-assistant';
import type { WorkflowCard, WorkflowParameterValue } from '../workflow';

@Component({
  selector: 'app-workflow-wizard',
  imports: [
    Button,
    Dialog,
    DialogFooter,
    FormField,
    Icon,
    IconButton,
    Progress,
    Textarea,
    WorkflowTextEditor,
    WorkflowWizardAssistant,
  ],
  templateUrl: './workflow-wizard.html',
  styleUrl: './workflow-wizard.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowWizard {
  readonly open = input.required<boolean>();
  readonly kind = input<'workflow' | 'job'>('workflow');
  readonly title = input.required<string>();
  readonly scheduled = input(false);
  readonly busy = input(false);
  readonly error = input('');
  readonly cards = input.required<WorkflowCard[]>();
  readonly questions = input.required<WizardQuestion[]>();
  readonly cancel = output<void>();
  readonly changed = output<void>();
  readonly confirm = output<ParameterLaunch>();

  private readonly injector = inject(Injector);
  private readonly answer = viewChild(Textarea);
  private readonly review = viewChild<ElementRef<HTMLElement>>('review');
  private readonly alert = viewChild<ElementRef<HTMLElement>>('alert');
  private readonly progress = viewChild<ElementRef<HTMLElement>>('progress');
  private readonly menuOpener = viewChild<ElementRef<HTMLButtonElement>>('menuOpener');
  private readonly editorOpener = viewChild<ElementRef<HTMLButtonElement>>('editorOpener');
  protected readonly editing = signal<WorkflowParameterValue | undefined>(undefined);
  protected readonly menu = signal(false);
  protected readonly tip = signal(false);
  protected pinned = false;
  protected readonly stepName = stepName;
  protected readonly position = signal(0);
  protected readonly invalid = signal(false);
  protected readonly previous = signal<string | undefined>(undefined);
  protected readonly revising = signal(false);
  protected readonly current = computed(() => this.questions()[this.position()]);
  // Key the question by identity so disclosures, the editor and local help start fresh on navigation.
  protected readonly active = computed(() => (this.current() ? [this.current()] : []));
  protected readonly usage = computed(() => {
    const question = this.current();
    return question ? parameterUsage(this.cards(), question.parameter.name, question.cardId) : [];
  });
  protected readonly last = computed(
    () => this.revising() || this.position() === this.questions().length - 1,
  );
  protected readonly answers = linkedSignal(() =>
    this.open() ? this.questions().map((q) => q.parameter.defaultValue ?? '') : [],
  );

  // The stepper follows the author's order. The API and retry key follow definition order.
  private readonly bindings = computed(() => {
    const values: WorkflowParameterValue[] = [];
    this.questions().forEach(({ parameter, cardId, index }, i) => {
      values[index] = { name: parameter.name, value: this.answers()[i], cardId };
    });
    return values;
  });
  protected readonly preview = computed(() => resolveBindings(this.cards(), this.bindings()));
  protected readonly complete = computed(() =>
    this.answers().every((value) => !this.problem(value)),
  );

  constructor() {
    afterRenderEffect(() => {
      if (this.error()) this.alert()?.nativeElement.focus();
    });
  }

  protected readonly label = questionLabel;
  protected readonly context = computed(() =>
    wizardContext(this.title(), this.questions(), this.position(), this.answers(), this.usage()),
  );

  protected problem(value: string): string {
    if (!value.trim()) return 'Enter an answer to continue.';
    return value.length > 65536 ? 'Use 65,536 characters or fewer.' : '';
  }

  protected edit(value: string): void {
    this.previous.set(undefined);
    this.invalid.set(false);
    this.answers.update((answers) =>
      answers.map((old, i) => (i === this.position() ? value : old)),
    );
    this.changed.emit();
  }

  protected insert(value: string): void {
    const before = this.answers()[this.position()];
    this.edit(value);
    this.previous.set(before);
    this.answer()?.focus();
  }

  protected undo(): void {
    const before = this.previous();
    if (before === undefined) return;
    this.edit(before);
    this.answer()?.focus();
  }

  protected finish(value?: string): void {
    if (value !== undefined) this.edit(value);
    this.editing.set(undefined);
    afterNextRender(() => this.editorOpener()?.nativeElement.focus(), { injector: this.injector });
  }

  protected hideTip(): void {
    this.pinned = false;
    this.tip.set(false);
  }

  protected escape(event: Event): void {
    if (this.tip()) this.hideTip();
    else if (this.menu()) {
      this.menu.set(false);
      this.menuOpener()?.nativeElement.focus();
    } else return;
    event.stopPropagation();
    event.preventDefault();
  }

  protected go(index: number, revising = false): void {
    if (this.busy()) return;
    this.previous.set(undefined);
    this.menu.set(false);
    this.hideTip();
    this.position.set(index);
    this.invalid.set(false);
    this.revising.set(revising);
    afterNextRender(
      () => {
        this.progress()?.nativeElement.scrollIntoView({ block: 'nearest' });
        this.answer()?.focus();
        this.review()?.nativeElement.focus();
      },
      { injector: this.injector },
    );
  }

  protected next(): void {
    if (this.problem(this.answers()[this.position()])) {
      this.invalid.set(true);
      this.answer()?.focus();
      return;
    }
    this.go(this.last() ? this.questions().length : this.position() + 1);
  }

  protected close(): void {
    if (this.busy()) return;
    this.previous.set(undefined);
    this.menu.set(false);
    this.hideTip();
    this.answers.set([]);
    this.position.set(0);
    this.invalid.set(false);
    this.revising.set(false);
    this.cancel.emit();
  }

  protected start(): void {
    if (
      !this.open() ||
      this.busy() ||
      this.editing() ||
      this.current() ||
      !this.complete() ||
      this.preview().error
    )
      return;
    this.confirm.emit({ values: this.bindings(), prompts: this.preview().prompts });
  }
}
