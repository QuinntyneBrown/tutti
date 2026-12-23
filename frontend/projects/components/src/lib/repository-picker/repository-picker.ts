import {
  ChangeDetectionStrategy, Component, ElementRef, Signal, afterRenderEffect,
  computed, inject, input, model, signal, viewChildren,
} from '@angular/core';
import { TUTTI_FORM_FIELD } from '../form-field/form-field-context';

export interface RepositorySource {
  names: Signal<readonly string[]>;
  loading: Signal<boolean>;
  failed: Signal<boolean>;
  load(): void;
}

@Component({
  selector: 'tutti-repository-picker',
  templateUrl: './repository-picker.html',
  styleUrl: './repository-picker.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RepositoryPicker {
  readonly repositories = input.required<RepositorySource>();
  readonly value = model('');
  readonly readonly = input(false);
  readonly maxlength = input(2048);
  protected readonly field = inject(TUTTI_FORM_FIELD);
  protected readonly id = this.field.claimLabel();
  protected readonly listId = this.id + '-repositories';
  protected readonly open = signal(false);
  protected readonly active = signal(-1);
  private readonly rows = viewChildren<ElementRef<HTMLElement>>('row');
  protected readonly matches = computed(() => {
    const query = this.value().trim().toLowerCase();
    return this.repositories().names().filter(name =>
      (query.includes('/') ? name : name.split('/')[1]).toLowerCase().includes(query));
  });

  constructor() {
    afterRenderEffect(() => {
      const index = this.active();
      if (index >= 0) this.rows()[index]?.nativeElement.scrollIntoView?.({ block: 'nearest' });
    });
  }

  protected show(): void {
    if (this.readonly() || this.open()) return;
    this.repositories().load();
    this.open.set(true);
  }

  protected close(): void {
    this.open.set(false);
    this.active.set(-1);
  }

  protected choose(name: string): void {
    this.value.set('https://github.com/' + name + '.git');
    this.close();
  }

  protected key(event: KeyboardEvent): void {
    if (event.isComposing || this.readonly()) return;
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      this.show();
      const count = this.matches().length;
      if (count) {
        const i = this.active();
        this.active.set(event.key === 'ArrowDown' ? (i + 1) % count : i <= 0 ? count - 1 : i - 1);
      }
    } else if (this.open() && event.key === 'Escape') {
      this.close();
    } else if (this.open() && event.key === 'Enter' && this.matches()[this.active()]) {
      this.choose(this.matches()[this.active()]);
    } else return;
    event.preventDefault();
    event.stopPropagation();
  }
}
