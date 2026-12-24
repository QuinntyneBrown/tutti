import {
  afterNextRender,
  booleanAttribute,
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  ElementRef,
  inject,
  input,
  model,
  signal,
  viewChild,
} from '@angular/core';
import { Splitter } from '../splitter/splitter';

/** Smallest panel sizes in pixels (L2-268 AC3). */
const PRIMARY_MIN = 360;
const SIDE_MIN = 560;
const TOP_MIN = 280;
const BOTTOM_MIN = 96;
/** The default Activity row, in rem (--factory-layout-activity-height). */
const BOTTOM_DEFAULT_REM = 14;

const clamp = (size: number, min: number, max: number) => Math.max(min, Math.min(max, size));

/**
 * The factory grid (MP Factory screen), on a native element, usually
 * `<main tutti-factory-layout id="main" tabindex="-1">`. The `[tuttiLayoutPrimary]`
 * panel (Computers) is the left column; the other panels stack in
 * `.factory-layout__side` (Jobs over a 14rem Activity row). Panels are drawn
 * apart by 1px lines. 5:7 from 992 px, stacked under.
 *
 * With `resizable`, from 992 px the two lines can be dragged (L2-268): the second side
 * panel goes in `[tuttiLayoutBottom]`. `primaryWidth` and `bottomHeight` are the chosen
 * sizes in pixels, null for the default; the host remembers them.
 */
@Component({
  selector: '[tutti-factory-layout]',
  imports: [Splitter],
  templateUrl: './layout.html',
  styleUrl: './layout.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'factory-layout',
    '[class.factory-layout--resizable]': 'dividers()',
    '[style.grid-template-columns]': 'columns()',
  },
})
export class FactoryLayout {
  readonly resizable = input(false, { transform: booleanAttribute });
  readonly primaryWidth = model<number | null>(null);
  readonly bottomHeight = model<number | null>(null);

  private readonly side = viewChild.required<ElementRef<HTMLElement>>('side');
  private readonly wide = signal(false);
  private readonly width = signal(0);
  /** The side column's height. */
  private readonly height = signal(0);
  private readonly bottomDefault = signal(BOTTOM_DEFAULT_REM * 16);

  protected readonly dividers = computed(
    () => this.resizable() && this.wide() && this.width() > 0 && this.height() > 0,
  );

  /** The primary column's width: the default 5:7 share, and the limits around it. */
  protected readonly primary = computed(() => {
    const room = this.width() - 1;
    const initial = Math.round((room * 5) / 12);
    const min = Math.min(PRIMARY_MIN, initial);
    const max = Math.max(min, room - SIDE_MIN);
    const chosen = this.primaryWidth();
    return { min, max, size: chosen === null ? initial : clamp(chosen, min, max) };
  });

  /** The Jobs row's height and limits; Activity takes the rest of the column. */
  protected readonly top = computed(() => {
    const room = this.height() - 1;
    const initial = room - this.bottomDefault();
    const min = Math.max(0, Math.min(TOP_MIN, initial));
    const max = Math.max(min, room - BOTTOM_MIN);
    const chosen = this.bottomHeight();
    return { min, max, size: chosen === null ? Math.max(min, initial) : clamp(room - chosen, min, max) };
  });

  // Null leaves the stylesheet's default, so an untouched layout has no inline sizes.
  protected readonly columns = computed(() =>
    this.dividers() && this.primaryWidth() !== null ? `${this.primary().size}px 1px minmax(0, 1fr)` : null,
  );
  protected readonly rows = computed(() =>
    this.dividers() && this.bottomHeight() !== null
      ? `minmax(0, 1fr) 1px ${this.height() - 1 - this.top().size}px`
      : null,
  );

  constructor() {
    const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    const destroy = inject(DestroyRef);
    afterNextRender(() => {
      const view = host.ownerDocument.defaultView;
      if (!this.resizable() || !view?.matchMedia || typeof ResizeObserver === 'undefined') return;
      const root = parseFloat(view.getComputedStyle(host.ownerDocument.documentElement).fontSize);
      if (root) this.bottomDefault.set(BOTTOM_DEFAULT_REM * root);
      // --layout-breakpoint-lg: under it the panels stack and there is nothing to drag.
      const query = view.matchMedia('(min-width: 62rem)');
      const watch = () => this.wide.set(query.matches);
      watch();
      query.addEventListener('change', watch);
      const observer = new ResizeObserver((entries) => {
        for (const { target, contentRect } of entries)
          if (target === host) this.width.set(Math.floor(contentRect.width));
          else this.height.set(Math.floor(contentRect.height));
      });
      observer.observe(host);
      observer.observe(this.side().nativeElement);
      destroy.onDestroy(() => {
        query.removeEventListener('change', watch);
        observer.disconnect();
      });
    });
  }

  protected resizeTop(size: number) {
    this.bottomHeight.set(this.height() - 1 - size);
  }
}
