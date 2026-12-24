import { Injectable, signal } from '@angular/core';

/** localStorage key that remembers the factory page's panel sizes in this browser (L2-268 AC5). */
export const FACTORY_PANES_KEY = 'tutti.factory.panes';

const size = (value: unknown) =>
  typeof value === 'number' && Number.isFinite(value) && value > 0 ? value : null;

function stored(): { primaryWidth?: unknown; bottomHeight?: unknown } {
  try {
    return JSON.parse(localStorage.getItem(FACTORY_PANES_KEY) ?? '{}') ?? {};
  } catch {
    return {};
  }
}

/** The sizes the owner dragged the factory page's dividers to, in pixels; null is the default. */
@Injectable({ providedIn: 'root' })
export class FactoryPanes {
  private readonly initial = stored();
  /** The Computers column's width. */
  readonly primaryWidth = signal(size(this.initial.primaryWidth));
  /** The Activity row's height. */
  readonly bottomHeight = signal(size(this.initial.bottomHeight));

  setPrimaryWidth(width: number | null): void {
    this.primaryWidth.set(width);
    this.save();
  }

  setBottomHeight(height: number | null): void {
    this.bottomHeight.set(height);
    this.save();
  }

  private save(): void {
    const primaryWidth = this.primaryWidth();
    const bottomHeight = this.bottomHeight();
    try {
      if (primaryWidth === null && bottomHeight === null) localStorage.removeItem(FACTORY_PANES_KEY);
      else localStorage.setItem(FACTORY_PANES_KEY, JSON.stringify({ primaryWidth, bottomHeight }));
    } catch {
      /* Keep the sizes until the page closes. */
    }
  }
}
