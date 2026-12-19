import { ChangeDetectionStrategy, Component } from '@angular/core';

/**
 * The factory grid (MP Factory screen), on a native element, usually
 * `<main tutti-factory-layout id="main" tabindex="-1">`. The `[tuttiLayoutPrimary]`
 * panel (Computers) is the left column; the other panels stack in
 * `.factory-layout__side` (Jobs over a 14rem Activity row). Panels are drawn
 * apart by a 1px gap over the line colour. 5:7 from 992 px, stacked under.
 */
@Component({
  selector: '[tutti-factory-layout]',
  templateUrl: './layout.html',
  styleUrl: './layout.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'factory-layout' },
})
export class FactoryLayout {}
