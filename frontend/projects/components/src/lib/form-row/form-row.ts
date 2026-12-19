import {
  ChangeDetectionStrategy,
  Component,
  ViewEncapsulation,
  booleanAttribute,
  computed,
  input,
} from '@angular/core';

/**
 * '2' and '3': equal columns; 'fill-auto': a wide field and one sized to its
 * content; 'fill-12': a wide field and a 12rem one (Repository beside Branch).
 */
export type FormRowLayout = '2' | '3' | 'fill-auto' | 'fill-12';

/**
 * Related fields side by side from 576 px, stacked on phones (L2-055).
 * Children may take `form-row__wide` (spans two columns) or `form-row__inline`
 * (a switch with its text, lined up with the fields beside it).
 * Unencapsulated so those element classes reach projected children.
 */
@Component({
  selector: 'tutti-form-row',
  templateUrl: './form-row.html',
  styleUrl: './form-row.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  encapsulation: ViewEncapsulation.None,
  host: { '[class]': 'classes()' },
})
export class FormRow {
  readonly layout = input<FormRowLayout>('2');
  readonly alignEnd = input(false, { transform: booleanAttribute });

  protected readonly classes = computed(() => {
    const layout = this.layout();
    return [
      'form-row',
      layout === '2' ? '' : `form-row--${layout}`,
      this.alignEnd() ? 'form-row--end' : '',
    ]
      .filter(Boolean)
      .join(' ');
  });
}
