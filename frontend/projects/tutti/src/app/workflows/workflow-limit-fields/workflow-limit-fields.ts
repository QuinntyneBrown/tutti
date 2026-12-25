import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { FormField, NumberField } from '@tutti/components';
import { validLimits, type WorkflowLimits } from '../workflow';

type Name = keyof WorkflowLimits;

/** The most a run may use, field by field (L2-282). An empty field is no limit. */
@Component({
  selector: 'app-workflow-limit-fields',
  imports: [FormField, NumberField],
  templateUrl: './workflow-limit-fields.html',
  styleUrl: './workflow-limit-fields.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowLimitFields {
  readonly limits = input<WorkflowLimits | undefined>();
  /** Without a value when there are no limits. */
  readonly changed = output<WorkflowLimits | undefined>();

  protected readonly fields: { name: Name; label: string; help: string }[] = [
    { name: 'elapsedHours', label: 'Elapsed time in hours', help: '' },
    { name: 'agentHours', label: 'Agent time in hours', help: '' },
    { name: 'attempts', label: 'Attempts', help: 'Retries, repairs and reviews count too.' },
    {
      name: 'usageUsd',
      label: 'Reported usage in USD',
      help: 'As reported by the agent. Your bill can differ.',
    },
  ];

  protected error(name: Name): string {
    const value = this.limits()?.[name];
    if (value === undefined || validLimits({ [name]: value })) return '';
    return name === 'attempts' && value > 0
      ? 'Enter a whole number, or leave it empty.'
      : 'Enter a number above 0, or leave it empty.';
  }

  protected set(name: Name, value: number | null): void {
    const next = { ...this.limits(), [name]: value ?? undefined };
    if (value === null) delete next[name];
    this.changed.emit(Object.keys(next).length ? next : undefined);
  }
}
