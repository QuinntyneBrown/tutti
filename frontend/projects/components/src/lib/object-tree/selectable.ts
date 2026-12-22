import { Directive, input, output } from '@angular/core';

export interface TreeActions {
  readonly path: readonly string[];
  readonly x: number;
  readonly y: number;
}

export interface TreeSelection {
  readonly path: readonly string[];
  readonly additive: boolean;
}

@Directive({
  selector: '[tuttiSelectable]',
  host: {
    '(click)': 'choose($event)',
    '(contextmenu)': 'context($event)',
    '(keydown)': 'keyboard($event)',
  },
})
export class Selectable {
  readonly tuttiSelectable = input.required<readonly string[]>();
  readonly activated = output<readonly string[]>();
  readonly actions = output<TreeActions>();

  readonly selectionRequested = output<TreeSelection>();

  protected choose(event: MouseEvent | KeyboardEvent) {
    event.stopPropagation();
    const path = this.tuttiSelectable();
    this.selectionRequested.emit({ path, additive: event.ctrlKey || event.metaKey });
    this.activated.emit(path);
  }

  protected context(event: MouseEvent) {
    event.preventDefault();
    this.actions.emit({ path: this.tuttiSelectable(), x: event.clientX, y: event.clientY });
  }

  protected keyboard(event: KeyboardEvent) {
    const element = event.currentTarget as HTMLElement;
    if (event.key === 'ContextMenu' || (event.shiftKey && event.key === 'F10')) {
      event.preventDefault();
      const { left, bottom } = element.getBoundingClientRect();
      this.actions.emit({ path: this.tuttiSelectable(), x: left, y: bottom });
    } else if (element.getAttribute('role') === 'treeitem' && ['Enter', ' '].includes(event.key)) {
      event.preventDefault();
      this.choose(event);
    }
  }
}
