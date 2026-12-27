import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  inject,
  input,
  model,
} from '@angular/core';
import { handleTabKey, tabIndexOf } from './roving-tabs';

let nextId = 0;

/** One underlined tab. `controls` is the id of the tab panel it shows. */
export interface Tab {
  readonly id: string;
  readonly label: string;
  readonly controls?: string;
  /** How many items the tab holds, shown after its label and part of its name. */
  readonly count?: number | null;
}

/**
 * Underlined tabs for sections inside a panel (docs and tools): an ARIA
 * tablist whose selected tab has default text and a 2px Signal underline.
 * ← / → move and select, Home / End jump; `selected` (the tab id) is two-way.
 */
@Component({
  selector: 'tutti-tabs',
  templateUrl: './tabs.html',
  styleUrl: './tabs.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Tabs {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  readonly tabs = input.required<readonly Tab[]>();
  /** The tab list's accessible name. */
  readonly label = input.required<string>();
  readonly selected = model('');

  /** The start of each tab's id (`<idPrefix>-<tab id>`), so a tab panel can name the tab that labels it. */
  readonly idPrefix = input(`tutti-tabs-${nextId++}`);
  protected readonly tabIndexOf = tabIndexOf;

  protected onKeydown(event: KeyboardEvent): void {
    handleTabKey(event, this.tabs, this.selected, this.host);
  }
}
