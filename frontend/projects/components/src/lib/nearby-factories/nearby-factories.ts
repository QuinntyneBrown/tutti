import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { Icon } from '../icon/icon';

/** A factory announcing itself on this network: name and online count only, never a join code. */
export interface NearbyFactory {
  readonly id: string;
  readonly name: string;
  /** Computers online in it. */
  readonly online: number;
}

let nextId = 0;

/**
 * Factories on this network (MP Welcome screen, L2-035): a bordered list of
 * peers announcing a factory, each with a Join button that emits `join`, an
 * empty line when none is found, and the mono line saying what it listens on.
 */
@Component({
  selector: 'tutti-nearby-factories',
  templateUrl: './nearby-factories.html',
  styleUrl: './nearby-factories.scss',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NearbyFactories {
  readonly factories = input.required<readonly NearbyFactory[]>();
  /** e.g. "listening on 239.42.0.7:5310 · Harbour Labs 5G". */
  readonly listen = input<string | null>(null);
  readonly heading = input('Factories on this network');
  readonly emptyText = input(
    'No factories found on this network yet. Create one, or ask someone in a factory for its join code.',
  );

  readonly join = output<NearbyFactory>();

  protected readonly titleId = `tutti-nearby-${nextId++}`;

  protected metaOf(factory: NearbyFactory): string {
    const computers = factory.online === 1 ? 'computer' : 'computers';
    return `${factory.online} ${computers} online · ask anyone in it for the join code`;
  }
}
