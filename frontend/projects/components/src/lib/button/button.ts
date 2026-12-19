import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  booleanAttribute,
  computed,
  inject,
  input,
} from '@angular/core';
import { Icon } from '../icon/icon';

export type ButtonVariant = 'primary' | 'secondary' | 'ghost' | 'danger' | 'danger-quiet' | 'link' | 'pill';
export type ButtonSize = 'sm' | 'md' | 'lg';

/**
 * The Tutti button, applied to a native <button> so it keeps its keyboard and
 * form behaviour: `<button tutti-button variant="primary">New job</button>`, or
 * to an <a href> for a link styled as a button. Busy shows a spinner in place of
 * the icon, sets aria-busy and disables the button (Magic Patterns ui.tsx); the
 * caller changes the label ("Queuing…"). `collapse` keeps only the icon under
 * 576px while the label stays for screen readers (the header's New job).
 */
@Component({
  selector: 'button[tutti-button], a[tutti-button]',
  templateUrl: './button.html',
  styleUrl: './button.scss',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class]': 'classes()',
    '[attr.type]': 'isButton ? type() : null',
    '[attr.disabled]': 'isButton && (disabled() || busy()) ? "" : null',
    '[attr.aria-disabled]': '!isButton && (disabled() || busy()) ? "true" : null',
    '[attr.aria-busy]': 'busy() ? "true" : null',
  },
})
export class Button {
  readonly variant = input<ButtonVariant>('secondary');
  readonly size = input<ButtonSize>('md');
  readonly type = input<'button' | 'submit' | 'reset'>('button');
  readonly busy = input(false, { transform: booleanAttribute });
  readonly disabled = input(false, { transform: booleanAttribute });
  /** Fills the width of its container. */
  readonly block = input(false, { transform: booleanAttribute });
  /** Under 576px shows only the icon; the label stays for screen readers. */
  readonly collapse = input(false, { transform: booleanAttribute });

  protected readonly isButton =
    inject<ElementRef<HTMLElement>>(ElementRef).nativeElement.tagName === 'BUTTON';

  protected readonly classes = computed(() => {
    let classes = `button button--${this.variant()} button--${this.size()}`;
    if (this.block()) classes += ' button--block';
    if (this.collapse()) classes += ' button--collapse';
    return classes;
  });
}
