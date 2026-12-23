import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  inject,
  input,
  linkedSignal,
  output,
  viewChild,
  viewChildren,
} from '@angular/core';
import {
  Button,
  Dialog,
  DialogFooter,
  FormField,
  Icon,
  IconButton,
  Textarea,
  TextField,
} from '@tutti/components';
import type { WorkflowParameter, WorkflowWizardSettings } from '../workflow';
import { defaultQuestion, type WizardQuestion } from '../wizard';

export type WizardChanges = Map<WorkflowParameter, WorkflowWizardSettings | undefined>;

@Component({
  selector: 'app-workflow-wizard-config',
  imports: [Button, Dialog, DialogFooter, FormField, Icon, IconButton, Textarea, TextField],
  templateUrl: './workflow-wizard-config.html',
  styleUrl: './workflow-wizard-config.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowWizardConfig {
  readonly open = input.required<boolean>();
  readonly questions = input.required<WizardQuestion[]>();
  readonly cancel = output<void>();
  readonly apply = output<WizardChanges>();

  protected readonly fields = [
    { key: 'question', label: 'Question', max: 200 },
    {
      key: 'hint',
      label: 'Hint',
      max: 500,
      placeholder: 'How should someone answer this question?',
    },
    {
      key: 'tooltip',
      label: 'Tooltip',
      max: 500,
      placeholder: 'Add extra context for anyone who needs it.',
    },
    {
      key: 'example',
      label: 'Example',
      max: 1000,
      placeholder: 'A sample answer they can insert.',
    },
  ] as const;
  protected readonly defaultQuestion = defaultQuestion;
  protected readonly items = linkedSignal(() =>
    this.open() ? this.questions().map((q) => ({ ...q, settings: { ...q.parameter.wizard } })) : [],
  );
  protected readonly active = linkedSignal(() =>
    this.open() ? this.questions()[0]?.index : undefined,
  );
  private readonly toggles = viewChildren<ElementRef<HTMLButtonElement>>('toggle');
  private readonly firstField = viewChild(TextField);
  private readonly injector = inject(Injector);

  protected toggleQuestion(index: number): void {
    this.active.update((current) => (current === index ? undefined : index));
    afterNextRender(() => this.firstField()?.focus(), { injector: this.injector });
  }

  protected edit(index: number, key: keyof Omit<WorkflowWizardSettings, 'order'>, value: string) {
    this.items.update((rows) =>
      rows.map((row) =>
        row.index === index
          ? { ...row, settings: { ...row.settings, [key]: value || undefined } }
          : row,
      ),
    );
  }

  protected move(position: number, offset: number) {
    const next = position + offset;
    const items = this.items().slice();
    if (next < 0 || next >= items.length) return;
    items.splice(next, 0, ...items.splice(position, 1));
    this.items.set(items);
    afterNextRender(() => this.toggles()[next]?.nativeElement.focus(), { injector: this.injector });
  }

  protected save() {
    const changes: WizardChanges = new Map();
    const moved = this.items().some((q, i) => q.index !== this.questions()[i].index);
    this.items().forEach(({ parameter, settings }, i) => {
      const wizard = { ...settings };
      if (moved) wizard.order = i + 1;
      for (const { key } of this.fields) if (!wizard[key]?.trim()) delete wizard[key];
      changes.set(parameter, Object.keys(wizard).length ? wizard : undefined);
    });
    this.apply.emit(changes);
  }
}
