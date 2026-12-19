import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  inject,
  input,
  output,
  signal,
  viewChild,
  viewChildren,
} from '@angular/core';
import { Icon, type IconName } from '../icon/icon';
import { IconButton } from '../icon-button/icon-button';

/** One action in a menu. */
export interface MenuItem {
  readonly id: string;
  readonly label: string;
  readonly icon?: IconName;
  /** A keyboard shortcut shown at the end, e.g. "C". */
  readonly shortcut?: string;
  /** Disabled items stay focusable and discoverable (aria-disabled). */
  readonly disabled?: boolean;
  /** Destructive: danger text; put it last, after a divider. */
  readonly danger?: boolean;
  readonly divider?: false;
}

/** A line between groups of items. */
export interface MenuDivider {
  readonly divider: true;
}

export type MenuEntry = MenuItem | MenuDivider;

let nextId = 0;

/**
 * An APG menu button (design system Menu): a ghost icon trigger with aria-haspopup="menu" and a
 * raised list of menuitems below it. Enter, Space and ↓ open on the first item, ↑ on the last;
 * ↑/↓ wrap, Home/End, letters type ahead; Enter runs the item and closes; Escape closes and returns
 * focus to the trigger; Tab and a click outside close. Emits the chosen item's id.
 */
@Component({
  selector: 'tutti-menu',
  templateUrl: './menu.html',
  styleUrl: './menu.scss',
  imports: [Icon, IconButton],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'menu-anchor',
    '(document:click)': 'onDocumentClick($event)',
  },
})
export class Menu {
  /** Accessible name of the trigger; names the object: "More actions for Fix flaky test". */
  readonly label = input.required<string>();
  /** Accessible name of the menu list, e.g. "Job actions". */
  readonly menuLabel = input<string>();
  readonly items = input.required<readonly MenuEntry[]>();
  readonly icon = input<IconName>('ellipsis');
  readonly selected = output<string>();

  protected readonly open = signal(false);
  protected readonly up = signal(false);
  protected readonly end = signal(false);
  protected readonly menuId = `tutti-menu-${++nextId}`;

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private readonly trigger = viewChild.required('trigger', { read: ElementRef<HTMLElement> });
  private readonly list = viewChild('list', { read: ElementRef<HTMLElement> });
  private readonly itemButtons = viewChildren('item', { read: ElementRef<HTMLButtonElement> });

  protected toggle(): void {
    if (this.open()) this.close(false);
    else this.show('first');
  }

  protected onTriggerKeydown(event: KeyboardEvent): void {
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      this.show(event.key === 'ArrowDown' ? 'first' : 'last');
    }
  }

  protected onMenuKeydown(event: KeyboardEvent): void {
    const buttons = this.buttons();
    const index = buttons.indexOf(document.activeElement as HTMLButtonElement);
    const move = (to: number) => {
      event.preventDefault();
      buttons[(to + buttons.length) % buttons.length]?.focus();
    };
    switch (event.key) {
      case 'ArrowDown':
        return move(index + 1);
      case 'ArrowUp':
        return move(index - 1);
      case 'Home':
        return move(0);
      case 'End':
        return move(buttons.length - 1);
      case 'Escape':
        event.preventDefault();
        event.stopPropagation();
        return this.close(true);
      case 'Tab':
        return this.close(true);
      default:
        if (event.key.length === 1 && event.key.trim() && !event.ctrlKey && !event.metaKey && !event.altKey) {
          this.typeAhead(event, index);
        }
    }
  }

  protected choose(item: MenuItem): void {
    if (item.disabled) return;
    this.selected.emit(item.id);
    this.close(true);
  }

  protected onDocumentClick(event: MouseEvent): void {
    if (this.open() && !this.host.nativeElement.contains(event.target as Node)) this.close(false);
  }

  private show(focus: 'first' | 'last'): void {
    this.up.set(false);
    this.end.set(false);
    this.open.set(true);
    afterNextRender(
      () => {
        this.place();
        const buttons = this.buttons();
        buttons[focus === 'first' ? 0 : buttons.length - 1]?.focus();
      },
      { injector: this.injector },
    );
  }

  private close(returnFocus: boolean): void {
    this.open.set(false);
    if (returnFocus) this.trigger().nativeElement.focus();
  }

  private buttons(): HTMLButtonElement[] {
    return this.itemButtons().map((ref) => ref.nativeElement);
  }

  private typeAhead(event: KeyboardEvent, index: number): void {
    const letter = event.key.toLowerCase();
    const buttons = this.buttons();
    for (let step = 1; step <= buttons.length; step++) {
      const candidate = buttons[(index + step) % buttons.length];
      if (candidate.textContent?.trim().toLowerCase().startsWith(letter)) {
        event.preventDefault();
        candidate.focus();
        return;
      }
    }
  }

  /** Flips the menu above or to the end edge when it would leave the viewport. */
  private place(): void {
    const list = this.list()?.nativeElement;
    if (!list || typeof window === 'undefined') return;
    const rect = list.getBoundingClientRect();
    const anchor = this.host.nativeElement.getBoundingClientRect();
    this.up.set(rect.bottom > window.innerHeight && anchor.top - rect.height > 0);
    this.end.set(rect.right > window.innerWidth && anchor.right - rect.width > 0);
  }
}
