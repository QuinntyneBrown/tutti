import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export type Priority = 'low' | 'normal' | 'high';

/**
 * A job's priority (Magic Patterns PriorityTag), shown only when it is not normal.
 * A visually hidden " priority" completes the word for screen readers.
 */
@Component({
  selector: 'tutti-priority-tag',
  templateUrl: './priority-tag.html',
  styleUrl: './priority-tag.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class]': 'classes()',
    '[hidden]': 'priority() === "normal"',
  },
})
export class PriorityTag {
  readonly priority = input.required<Priority>();

  protected readonly classes = computed(() =>
    this.priority() === 'normal' ? '' : `priority-tag priority-tag--${this.priority()}`,
  );
}
