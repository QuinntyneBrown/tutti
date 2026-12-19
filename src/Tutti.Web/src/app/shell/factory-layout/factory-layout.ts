import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/**
 * The factory grid from the Magic Patterns Factory screen: Computers on the
 * left, Jobs over Activity on the right. Region content is projected through
 * the [network], [jobs] and [activity] slots.
 */
@Component({
  selector: 'app-factory-layout',
  templateUrl: './factory-layout.html',
  styleUrl: './factory-layout.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FactoryLayout {
  readonly busy = input(false);
}
