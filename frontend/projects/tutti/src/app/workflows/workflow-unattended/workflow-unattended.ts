import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Checkbox, FormField, Select } from '@tutti/components';
import { heldLists, reviewedLists, type WorkflowCard, type WorkflowPolicy } from '../workflow';

/** Leaves out what is off, so a workflow without settings stays as it was. */
function compact<T extends object>(value: T): T | undefined {
  const on = Object.entries(value).filter(([, v]) => v);
  return on.length ? (Object.fromEntries(on) as T) : undefined;
}

/** What the workflow may do by itself while nobody watches (L1-032). Everything is off at first. */
@Component({
  selector: 'app-workflow-unattended',
  imports: [Checkbox, FormField, Select],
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
  protected readonly visible = computed(() => this.reviewed() || this.held() || !!this.policy());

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

  protected set(change: Partial<WorkflowPolicy>): void {
    this.changed.emit(compact({ ...this.policy(), ...change }));
  }
}
