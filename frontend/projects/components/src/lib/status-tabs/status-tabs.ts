import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  inject,
  input,
  model,
} from '@angular/core';
import { handleTabKey, tabIndexOf } from '../tabs/roving-tabs';

/** One status filter. A count of null or undefined is left out (All, or while loading). */
export interface StatusTab {
  readonly id: string;
  readonly label: string;
  readonly count?: number | null;
  /** The id of the list this tab filters. */
  readonly controls?: string;
}

/**
 * The Jobs panel filter (MP jobs filter, L2-036): All · Blocked · Queued ·
 * Running · Done, each but All with a mono count that is part of its name
 * ("Queued 4"). An ARIA tablist with a roving tab stop: ← / → move and
 * select, Home / End jump. `selected` (the tab id) is two-way.
 * Under 576 px the tabs stay on one line and scroll sideways (L2-055 AC1).
 */
@Component({
  selector: 'tutti-status-tabs',
  templateUrl: './status-tabs.html',
  styleUrl: './status-tabs.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StatusTabs {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  readonly tabs = input.required<readonly StatusTab[]>();
  readonly label = input('Filter by status');
  readonly selected = model('');

  protected readonly tabIndexOf = tabIndexOf;

  protected nameOf(tab: StatusTab): string {
    return tab.count == null ? tab.label : `${tab.label} ${tab.count}`;
  }

  protected onKeydown(event: KeyboardEvent): void {
    handleTabKey(event, this.tabs, this.selected, this.host);
  }
}
