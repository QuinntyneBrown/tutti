import {
  ChangeDetectionStrategy,
  Component,
  Injector,
  afterNextRender,
  computed,
  inject,
  input,
  output,
  viewChildren,
} from '@angular/core';
import {
  Button,
  Checkbox,
  FormField,
  Icon,
  IconButton,
  Select,
  TextField,
  Textarea,
} from '@tutti/components';
import type { WorkflowCard, WorkflowDecision, WorkflowQuestion } from '../workflow';
import { stepsBefore } from '../workflow';

const ROUNDS = 3;

/** What a pause asks the owner (L2-286 AC1): approval, what follows a decline, and questions. */
@Component({
  selector: 'app-workflow-decision-editor',
  imports: [Button, Checkbox, FormField, Icon, IconButton, Select, TextField, Textarea],
  templateUrl: './workflow-decision-editor.html',
  styleUrl: './workflow-decision-editor.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowDecisionEditor {
  private readonly injector = inject(Injector);
  private readonly texts = viewChildren<TextField>('question');
  readonly card = input.required<WorkflowCard>();
  readonly cards = input.required<WorkflowCard[]>();
  readonly busy = input(false);
  readonly problem = input('');
  readonly changed = output<WorkflowDecision | undefined>();

  protected readonly decision = computed<WorkflowDecision>(() => this.card().decision ?? {});
  protected readonly questions = computed(() => this.decision().questions ?? []);
  protected readonly targets = computed(() => {
    const before = stepsBefore(this.cards(), this.card().id);
    return [
      { value: '', label: 'Stop this branch' },
      ...this.cards()
        .filter((c) => before.has(c.id) && c.kind !== 'pause' && c.kind !== 'workflow')
        .map((c) => ({
          value: String(c.id),
          label: `Send back to ${c.id}. ${c.title || c.prompt.trim().split('\n')[0].slice(0, 60) || 'Job'}`,
        })),
    ];
  });
  protected readonly rounds = Array.from({ length: 10 }, (_, i) => ({ value: String(i + 1) }));
  protected readonly types = [
    { value: 'text', label: 'Text' },
    { value: 'choice', label: 'One choice' },
    { value: 'choices', label: 'Several choices' },
    { value: 'files', label: 'Files from earlier steps' },
  ];

  protected set(patch: Partial<WorkflowDecision>): void {
    const next = { ...this.decision(), ...patch };
    if (!next.approval) {
      delete next.backTo;
      delete next.rounds;
    }
    if (!next.questions?.length) delete next.questions;
    this.changed.emit(next.approval || next.questions ? next : undefined);
  }

  protected back(value: string): void {
    this.set(
      value
        ? { backTo: Number(value), rounds: this.decision().rounds ?? ROUNDS }
        : { backTo: undefined, rounds: undefined },
    );
  }

  protected add(): void {
    this.set({ questions: [...this.questions(), { name: '', text: '', type: 'text' }] });
    afterNextRender(() => this.texts().at(-1)?.focus(), { injector: this.injector });
  }

  protected edit(index: number, patch: Partial<WorkflowQuestion>): void {
    this.set({ questions: this.questions().map((q, i) => (i === index ? { ...q, ...patch } : q)) });
  }

  protected type(index: number, value: string): void {
    const type = value as WorkflowQuestion['type'];
    const options =
      type === 'choice' || type === 'choices' ? (this.questions()[index].options ?? []) : undefined;
    this.edit(index, { type, options });
  }

  protected setOptions(index: number, text: string): void {
    this.edit(index, { options: text.split('\n') });
  }

  protected remove(index: number): void {
    this.set({ questions: this.questions().filter((_, i) => i !== index) });
  }
}
