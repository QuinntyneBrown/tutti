import { ElementRef, type Signal, type WritableSignal } from '@angular/core';

/** Something a tab list can select, by id. */
export interface TabItem {
  readonly id: string;
}

/**
 * Keyboard for a tablist with automatic activation (APG Tabs): ← / → move
 * between tabs (wrapping), Home / End go to the ends; the tab moved to is
 * selected and focused. Only the selected tab is in the tab order.
 */
export function handleTabKey<T extends TabItem>(
  event: KeyboardEvent,
  tabs: Signal<readonly T[]>,
  selected: WritableSignal<string>,
  host: ElementRef<HTMLElement>,
): void {
  const items = tabs();
  if (items.length === 0) return;
  const current = Math.max(
    0,
    items.findIndex((tab) => tab.id === selected()),
  );
  let next: number;
  switch (event.key) {
    case 'ArrowRight':
      next = (current + 1) % items.length;
      break;
    case 'ArrowLeft':
      next = (current - 1 + items.length) % items.length;
      break;
    case 'Home':
      next = 0;
      break;
    case 'End':
      next = items.length - 1;
      break;
    default:
      return;
  }
  event.preventDefault();
  selected.set(items[next].id);
  host.nativeElement.querySelectorAll<HTMLElement>('[role="tab"]')[next]?.focus();
}

/** The tab index of a tab: 0 for the selected one (or the first if none is), -1 otherwise. */
export function tabIndexOf<T extends TabItem>(
  tab: T,
  index: number,
  tabs: readonly T[],
  selected: string,
): number {
  const anySelected = tabs.some((t) => t.id === selected);
  return tab.id === selected || (!anySelected && index === 0) ? 0 : -1;
}
