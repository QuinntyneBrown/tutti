import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  afterRenderEffect,
  computed,
  input,
  linkedSignal,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { Button, Dialog, DialogFooter, Form, FormField, TextField } from '@tutti/components';
import { resolvePrompts, type ParameterGroup, type ParameterLaunch } from '../parameters';
import type { WorkflowCard, WorkflowParameterValue } from '../workflow';

@Component({
  imports: [Button, Dialog, DialogFooter, Form, FormField, TextField],
  selector: 'app-workflow-parameter-dialog',
  styleUrl: './workflow-parameter-dialog.scss',
  templateUrl: './workflow-parameter-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowParameterDialog {
  readonly open = input.required<boolean>();
  readonly busy = input(false);
  readonly error = input('');
  readonly cards = input.required<WorkflowCard[]>();
  readonly groups = input.required<ParameterGroup[]>();
  readonly cancel = output<void>();
  readonly changed = output<void>();
  readonly confirm = output<ParameterLaunch>();
  private readonly alert = viewChild<ElementRef<HTMLElement>>('alert');
  protected readonly missing = signal<WorkflowParameterValue | undefined>(undefined);
  protected readonly inputs = linkedSignal(() => (this.open() ? this.groups() : []));
  protected readonly preview = computed(() => resolvePrompts(this.cards(), this.inputs()));

  constructor() {
    afterRenderEffect(() => {
      if (this.error()) this.alert()?.nativeElement.focus();
    });
  }

  protected edit(group: ParameterGroup, field: WorkflowParameterValue, value: string): void {
    this.missing.set(undefined);
    this.changed.emit();
    this.inputs.update((groups) =>
      groups.map((g) =>
        g === group
          ? { ...g, fields: g.fields.map((f) => (f === field ? { ...f, value } : f)) }
          : g,
      ),
    );
  }

  protected close(): void {
    this.missing.set(undefined);
    this.cancel.emit();
  }

  protected start(): void {
    if (this.busy() || !this.open()) return;
    const values = this.inputs().flatMap((group) => group.fields);
    const missing = values.find((field) => !field.value.trim());
    this.missing.set(missing);
    if (missing) return;
    if (this.preview().error) {
      this.alert()?.nativeElement.focus();
      return;
    }
    this.confirm.emit({ prompts: this.preview().prompts, values });
  }
}
