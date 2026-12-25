import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Checkbox, FormField, NumberField, Select } from '@tutti/components';
import { WorkflowEmailSettings } from '../workflow-email-settings/workflow-email-settings';
import { WorkflowLimitFields } from '../workflow-limit-fields/workflow-limit-fields';
import { heldLists, reviewedLists, type WorkflowCard, type WorkflowPolicy } from '../workflow';

/** Leaves out what is off, so a workflow without settings stays as it was. */
function compact<T extends object>(value: T): T | undefined {
  const on = Object.entries(value).filter(([, v]) => v);
  return on.length ? (Object.fromEntries(on) as T) : undefined;
}

/** What the workflow may do by itself while nobody watches (L1-032). Everything is off at first. */
@Component({
  selector: 'app-workflow-unattended',
  imports: [Checkbox, FormField, NumberField, Select, WorkflowEmailSettings, WorkflowLimitFields],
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

  protected readonly rounds = ['0', '1', '2', '3', '4', '5'].map((value) => ({ value }));
  protected readonly held = computed(() => heldLists(this.cards()));
  protected readonly stalledError = computed(() => {
    const minutes = this.policy()?.email?.stalled;
    return minutes && !(Number.isInteger(minutes) && minutes >= 5 && minutes <= 1440)
      ? 'Enter 5 to 1440 minutes.'
      : '';
  });

  /** Only merged changes can be verified, so the final check is released only with merging. */
  protected integrate(on: boolean): void {
    this.set({
      integrate: on,
      ...(on ? {} : { release: compact({ ...this.policy()?.release, final: false }) }),
    });
  }

  protected release(change: NonNullable<WorkflowPolicy['release']>): void {
    this.set({ release: compact({ ...this.policy()?.release, ...change }) });
  }

  protected email(change: NonNullable<WorkflowPolicy['email']>): void {
    this.set({ email: compact({ ...this.policy()?.email, ...change }) });
  }

  protected set(change: Partial<WorkflowPolicy>): void {
    this.changed.emit(compact({ ...this.policy(), ...change }));
  }
}
