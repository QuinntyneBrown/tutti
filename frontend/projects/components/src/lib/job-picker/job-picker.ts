import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  booleanAttribute,
  computed,
  inject,
  input,
  model,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { Icon } from '../icon/icon';
import { TUTTI_FORM_FIELD, uniqueId } from '../form-field/form-field-context';

/** A job or whole workflow the picker can offer: its ID, title, status and optional kind. */
export interface JobOption {
  readonly id: string;
  readonly title: string;
  readonly status: string;
  readonly kind?: 'job' | 'workflow';
}

/** The most matches listed at once. */
const MAX_MATCHES = 8;

/**
 * Picks jobs by title (New job's Runs after, L2-037): the picked jobs are chips with a × to
 * remove, followed by a combobox that lists the jobs whose title contains what is typed
 * (case-insensitive, not those already picked, at most 8) with their status. Arrow keys move,
 * Enter or a click picks, Escape closes, Backspace in an empty field removes the last chip.
 * The value is the picked job IDs. Shaped like the Tag input; the list is the Menu surface.
 */
@Component({
  selector: 'tutti-job-picker',
  templateUrl: './job-picker.html',
  styleUrl: './job-picker.scss',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'job-picker',
    '[class.job-picker--disabled]': 'disabled()',
    '[class.job-picker--invalid]': 'ariaInvalid() === "true"',
  },
})
export class JobPicker {
  private readonly field = inject(TUTTI_FORM_FIELD, { optional: true });
  private readonly ownId = this.field?.claimLabel() ?? uniqueId('job-picker');
  private readonly fieldRef = viewChild.required<ElementRef<HTMLInputElement>>('field');

  readonly options = input<readonly JobOption[]>([]);
  readonly value = model<readonly string[]>([]);
  readonly placeholder = input('');
  readonly ariaLabel = input<string | undefined>(undefined);
  readonly disabled = input(false, { transform: booleanAttribute });
  readonly invalid = input(false, { transform: booleanAttribute });
  readonly touch = output<void>();

  protected readonly query = signal('');
  protected readonly open = signal(false);
  protected readonly active = signal(0);
  protected readonly id = computed(() => this.ownId);
  protected readonly listId = `${this.ownId}-list`;
  protected readonly ariaInvalid = computed(() => (this.invalid() || this.field?.invalid() ? 'true' : null));
  protected readonly describedBy = computed(() => this.field?.describedBy() ?? null);

  protected readonly showKind = computed(
    () => this.options().some((o) => o.kind !== undefined) || this.value().some((v) => v.startsWith('workflow:')),
  );

  /** The picked jobs or workflows, in the order picked; an unknown ID shows as "job <8 chars>" or "workflow <8 chars>". */
  protected readonly picked = computed(() =>
    this.value().map((id) => {
      const found = this.options().find((o) => o.id === id);
      if (found) return found;
      const isWorkflow = id.startsWith('workflow:');
      const raw = isWorkflow ? id.slice(9) : id;
      return {
        id,
        title: `${isWorkflow ? 'workflow' : 'job'} ${raw.slice(0, 8)}`,
        status: '',
        ...(isWorkflow ? { kind: 'workflow' as const } : this.showKind() ? { kind: 'job' as const } : {}),
      };
    }),
  );
  protected readonly matches = computed(() => {
    const q = this.query().trim().toLowerCase();
    if (!q) return [];
    const taken = new Set(this.value());
    return this.options()
      .filter((o) => {
        if (taken.has(o.id)) return false;
        const raw = o.id.startsWith('workflow:') ? o.id.slice(9) : o.id;
        return o.title.toLowerCase().includes(q) || raw.toLowerCase().includes(q);
      })
      .slice(0, MAX_MATCHES);
  });
  protected readonly expanded = computed(() => this.open() && this.query().trim() !== '');
  protected readonly activeId = computed(() =>
    this.expanded() && this.matches().length ? this.optionId(this.active()) : null,
  );

  focus(options?: FocusOptions): void {
    this.fieldRef().nativeElement.focus(options);
  }

  protected optionId(index: number): string {
    return `${this.ownId}-option-${index}`;
  }

  protected onInput(event: Event): void {
    this.query.set((event.target as HTMLInputElement).value);
    this.active.set(0);
    this.open.set(true);
  }

  protected onKeydown(event: KeyboardEvent): void {
    const count = this.matches().length;
    switch (event.key) {
      case 'ArrowDown':
        event.preventDefault();
        this.open.set(true);
        if (count) this.active.set((this.active() + 1) % count);
        break;
      case 'ArrowUp':
        event.preventDefault();
        if (count) this.active.set((this.active() - 1 + count) % count);
        break;
      case 'Enter':
        if (this.expanded() && count) {
          event.preventDefault();
          this.pick(this.matches()[this.active()]);
        }
        break;
      case 'Escape':
        if (this.expanded()) {
          event.preventDefault();
          event.stopPropagation(); // close the list, not the dialog
          this.open.set(false);
        }
        break;
      case 'Backspace':
        if (this.query() === '' && this.value().length) this.value.set(this.value().slice(0, -1));
        break;
    }
  }

  protected onBlur(): void {
    this.open.set(false);
    this.touch.emit();
  }

  /** mousedown, so the field keeps focus and the list is still there when the pick lands. */
  protected onOptionDown(event: MouseEvent, option: JobOption): void {
    event.preventDefault();
    this.pick(option);
  }

  protected remove(id: string): void {
    this.value.set(this.value().filter((v) => v !== id));
  }

  private pick(option: JobOption): void {
    if (!this.value().includes(option.id)) this.value.set([...this.value(), option.id]);
    this.query.set('');
    this.fieldRef().nativeElement.value = '';
    this.open.set(false);
    this.active.set(0);
  }
}
