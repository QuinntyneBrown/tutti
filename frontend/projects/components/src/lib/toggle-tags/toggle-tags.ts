import {
  ChangeDetectionStrategy,
  Component,
  booleanAttribute,
  input,
  model,
  output,
} from '@angular/core';

/**
 * Toggle tags (Magic Patterns, the job kinds a computer takes): a labelled group
 * of 28px mono `aria-pressed` buttons; pressed is raised with a strong line.
 * `value` holds the pressed options, in the options' order.
 */
@Component({
  selector: 'tutti-toggle-tags',
  templateUrl: './toggle-tags.html',
  styleUrl: './toggle-tags.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'toggle-tags',
    role: 'group',
    '[attr.aria-label]': 'ariaLabel()',
  },
})
export class ToggleTags {
  readonly ariaLabel = input.required<string>();
  readonly options = input<readonly string[]>([]);
  readonly value = model<readonly string[]>([]);
  readonly disabled = input(false, { transform: booleanAttribute });
  readonly touch = output<void>();

  protected toggle(option: string): void {
    const pressed = new Set(this.value());
    if (pressed.has(option)) {
      pressed.delete(option);
    } else {
      pressed.add(option);
    }
    this.value.set(this.options().filter((o) => pressed.has(o)));
  }
}
