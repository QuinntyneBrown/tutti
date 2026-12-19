import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  afterRenderEffect,
  booleanAttribute,
  computed,
  inject,
  input,
  signal,
} from '@angular/core';

let nextId = 0;

/**
 * Names an icon-only button on hover and keyboard focus (APG Tooltip). Wrap the
 * trigger, whose aria-label should say the same words:
 * `<tutti-tooltip text="Settings"><button tutti-icon-button label="Settings">…</button></tutti-tooltip>`.
 * Esc hides it without moving focus. Never put interactive or essential content in it.
 */
@Component({
  selector: 'tutti-tooltip',
  templateUrl: './tooltip.html',
  styleUrl: './tooltip.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class]': 'classes()',
    '(keydown.escape)': 'dismissed.set(true)',
    '(mouseleave)': 'dismissed.set(false)',
    '(focusout)': 'dismissed.set(false)',
  },
})
export class Tooltip {
  readonly text = input.required<string>();
  /** A keyboard shortcut shown after the text, as in "Copy code C". */
  readonly shortcut = input('');
  /** Points the trigger's aria-describedby at the bubble, for words beyond its name. */
  readonly describes = input(false, { transform: booleanAttribute });

  protected readonly id = `tutti-tooltip-${nextId++}`;
  protected readonly dismissed = signal(false);
  protected readonly classes = computed(
    () => `has-tooltip${this.dismissed() ? ' has-tooltip--dismissed' : ''}`,
  );

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

  constructor() {
    afterRenderEffect(() => {
      const trigger = this.host.firstElementChild;
      if (!trigger || trigger.classList.contains('tooltip')) {
        return;
      }
      if (this.describes()) {
        trigger.setAttribute('aria-describedby', this.id);
      } else if (trigger.getAttribute('aria-describedby') === this.id) {
        trigger.removeAttribute('aria-describedby');
      }
    });
  }
}
