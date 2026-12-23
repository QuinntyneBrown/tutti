import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  effect,
  inject,
  input,
  output,
  viewChild,
  viewChildren,
} from '@angular/core';
import { Button, FormField, Icon, IconButton, TextField } from '@tutti/components';
import type { WorkflowParameter } from '../workflow';
import { validName, type ParameterProblem, type ParameterRename } from '../parameters';

@Component({
  imports: [Button, FormField, Icon, IconButton, TextField],
  selector: 'app-workflow-parameters-editor',
  host: { '[class.workflow-params-panel]': 'shared()' },
  styleUrl: './workflow-parameters-editor.scss',
  templateUrl: './workflow-parameters-editor.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowParametersEditor {
  private readonly injector = inject(Injector);
  private readonly panel = viewChild.required<ElementRef<HTMLDetailsElement>>('panel');
  private readonly names = viewChildren<TextField>('name');
  private readonly addButton = viewChild.required<unknown, ElementRef<HTMLButtonElement>>(
    'addButton',
    {
      read: ElementRef,
    },
  );
  readonly shared = input(false);
  readonly pause = input(false);
  readonly parameters = input.required<WorkflowParameter[]>();
  readonly problem = input<ParameterProblem>();
  readonly busy = input(false);
  readonly changed = output<WorkflowParameter[]>();
  readonly renamed = output<ParameterRename>();
  protected originalName = '';

  protected rename(index: number, to: string): void {
    const from = this.originalName;
    if (from === to || !validName.test(from) || !validName.test(to)) return;
    if (this.parameters().some((p, i) => i !== index && (p.name === from || p.name === to))) return;
    this.renamed.emit({ from, to });
  }

  constructor() {
    effect(() => {
      if (this.problem()) this.panel().nativeElement.open = true;
    });
  }

  protected add(): void {
    this.changed.emit([...this.parameters(), { name: '' }]);
    afterNextRender(() => this.names().at(-1)?.focus(), { injector: this.injector });
  }

  protected edit(index: number, patch: Partial<WorkflowParameter>): void {
    this.changed.emit(
      this.parameters().map((field, i) => (i === index ? { ...field, ...patch } : field)),
    );
  }

  protected remove(index: number): void {
    this.changed.emit(this.parameters().filter((_, i) => index !== i));
    afterNextRender(
      () => {
        const next = this.names()[index] ?? this.names().at(-1);
        if (next) next.focus();
        else this.addButton().nativeElement.focus();
      },
      { injector: this.injector },
    );
  }
}
