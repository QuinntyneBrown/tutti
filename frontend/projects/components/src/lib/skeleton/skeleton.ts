import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export type SkeletonShape = 'text' | 'title' | 'tag' | 'track' | 'circle' | 'ring';
export type SkeletonWidth = 'auto' | 'fill' | 'w-2-3' | 'w-3-4';

/**
 * A decorative pulsing block in the shape of what is loading. The loading
 * container carries aria-busy and a label ("Loading jobs"), not the blocks.
 * `<tutti-skeleton shape="tag" />`, `<tutti-skeleton width="fill" />`
 */
@Component({
  selector: 'tutti-skeleton',
  templateUrl: './skeleton.html',
  styleUrl: './skeleton.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    'aria-hidden': 'true',
    '[class]': 'classes()',
  },
})
export class Skeleton {
  readonly shape = input<SkeletonShape>('text');
  readonly width = input<SkeletonWidth>('auto');

  protected readonly classes = computed(() => {
    const width = this.width() === 'auto' ? '' : ` skeleton--${this.width()}`;
    return `skeleton skeleton--${this.shape()}${width}`;
  });
}
