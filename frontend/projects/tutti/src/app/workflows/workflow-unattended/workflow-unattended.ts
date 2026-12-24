import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Checkbox } from '@tutti/components';
import { reviewedLists, type WorkflowCard, type WorkflowPolicy } from '../workflow';

/** What the workflow may do by itself while nobody watches (L1-032). Everything is off at first. */
@Component({
  selector: 'app-workflow-unattended',
  imports: [Checkbox],
  templateUrl: './workflow-unattended.html',
  styleUrl: './workflow-unattended.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowUnattended {
  readonly policy = input<WorkflowPolicy | undefined>();
  readonly cards = input.required<WorkflowCard[]>();
  readonly busy = input(false);
  readonly changed = output<WorkflowPolicy | undefined>();
  /** Accepted changes and releases exist only for a list whose changes are reviewed. */
  protected readonly reviewed = computed(() => reviewedLists(this.cards()));

  protected set(change: Partial<WorkflowPolicy>): void {
    const next = Object.fromEntries(
      Object.entries({ ...this.policy(), ...change }).filter(([, value]) => value),
    ) as WorkflowPolicy;
    this.changed.emit(Object.keys(next).length ? next : undefined);
  }
}
