import {
  ChangeDetectionStrategy,
  Component,
  booleanAttribute,
  computed,
  input,
} from '@angular/core';

let nextId = 0;

/**
 * A factory panel (MP Factory screen), on a native section:
 * `<section tutti-panel heading="Jobs">`. The section is labelled by its h2
 * title, which takes focus (tabindex -1) so a skip link or a page change can
 * move to it. `[tuttiPanelHead]` content sits in the head beside the title
 * (status tabs), `[tuttiPanelLead]` sits above the scroll area (filters, the
 * ring), and the rest scrolls inside the panel.
 */
@Component({
  selector: 'section[tutti-panel]',
  templateUrl: './panel.html',
  styleUrl: './panel.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'panel',
    '[attr.aria-labelledby]': 'titleId()',
  },
})
export class Panel {
  readonly heading = input.required<string>();
  /** The title's id; generated when not given. */
  readonly headingId = input<string | null>(null);
  readonly meta = input<string | null>(null);
  readonly metaMono = input(false, { transform: booleanAttribute });
  /** Centre the head's items (when it holds status tabs) instead of aligning baselines. */
  readonly centerHead = input(false, { transform: booleanAttribute });
  /** Draw a 1px line above the scroll area. */
  readonly ruled = input(false, { transform: booleanAttribute });
  /**
   * Make the scroll area a focusable region named by the title, so it scrolls from the keyboard
   * when it holds nothing focusable, e.g. the Activity feed (WCAG 2.1.1; axe scrollable-region-focusable).
   */
  readonly keyboardScroll = input(false, { transform: booleanAttribute });

  private readonly generatedId = `tutti-panel-${nextId++}`;
  protected readonly titleId = computed(() => this.headingId() ?? this.generatedId);
}
