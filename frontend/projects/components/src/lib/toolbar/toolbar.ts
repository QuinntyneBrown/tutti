import { ChangeDetectionStrategy, Component, ViewEncapsulation, input } from '@angular/core';

/**
 * A row of controls (Issues Viewer and docs): projected controls wrap with an
 * 8px gap; a search field grows. With a label it is a named group. It is not
 * an ARIA toolbar (no arrow-key roving), so each control keeps its tab stop.
 */
@Component({
  selector: 'tutti-toolbar',
  templateUrl: './toolbar.html',
  styleUrl: './toolbar.scss',
  // The search rule styles projected controls, so styles are not scoped; every rule starts at .toolbar.
  encapsulation: ViewEncapsulation.None,
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'toolbar',
    '[attr.role]': 'label() ? "group" : null',
    '[attr.aria-label]': 'label()',
  },
})
export class Toolbar {
  readonly label = input<string | null>(null);
}
