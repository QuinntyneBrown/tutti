import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export type AvatarSize = 'sm' | 'md' | 'lg';

/**
 * Initials or an icon in a rounded tile on the raised ground. Decorative next to
 * a name; give it a label to make it an image named by that label.
 * `<tutti-avatar>AM</tutti-avatar>`, `<tutti-avatar label="Ada Moss" src="/ada.png" />`
 */
@Component({
  selector: 'tutti-avatar',
  templateUrl: './avatar.html',
  styleUrl: './avatar.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class]': 'classes()',
    '[attr.role]': 'label() ? "img" : null',
    '[attr.aria-label]': 'label() || null',
    '[attr.aria-hidden]': 'label() ? null : "true"',
  },
})
export class Avatar {
  readonly size = input<AvatarSize>('md');
  /** Accessible name; leave empty when a name is shown beside the avatar. */
  readonly label = input('');
  /** A picture shown in place of the projected initials or icon. */
  readonly src = input<string | null>(null);

  protected readonly classes = computed(() => `avatar avatar--${this.size()}`);
}
