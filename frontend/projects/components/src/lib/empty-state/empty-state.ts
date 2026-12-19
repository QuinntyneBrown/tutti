import { ChangeDetectionStrategy, Component, booleanAttribute, computed, input } from '@angular/core';
import { Icon, type IconName } from '../icon/icon';

export type EmptyStateLayout = 'start' | 'center';

/**
 * An empty or error state inside a panel (Magic Patterns: left-aligned, no illustration): a 14px
 * semibold title, muted text and one action projected as content. `center` is the whole-page layout
 * for docs and the Issues Viewer; `error` makes it role="alert" (Couldn't load jobs).
 */
@Component({
  selector: 'tutti-empty-state',
  templateUrl: './empty-state.html',
  styleUrl: './empty-state.scss',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class]': 'classes()',
    '[attr.role]': 'error() ? "alert" : null',
  },
})
export class EmptyState {
  readonly heading = input.required<string>();
  readonly text = input<string>();
  readonly layout = input<EmptyStateLayout>('start');
  readonly compact = input(false, { transform: booleanAttribute });
  readonly error = input(false, { transform: booleanAttribute });
  /** An optional 48px icon tile above the title. */
  readonly icon = input<IconName>();

  protected readonly classes = computed(
    () =>
      'empty' +
      (this.layout() === 'start' ? ' empty--start' : '') +
      (this.compact() ? ' empty--compact' : ''),
  );
}
