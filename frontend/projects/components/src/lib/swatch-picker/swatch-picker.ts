import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  booleanAttribute,
  computed,
  input,
  model,
  viewChildren,
} from '@angular/core';

/** One named colour option in a constrained palette (L2-215). */
export interface PaletteSwatch {
  readonly id: string;
  readonly name: string;
  readonly color: string;
  readonly disabled?: boolean;
}

/** Default Tutti-aligned constrained chart and style palette. */
export const TUTTI_PALETTE_SWATCHES: readonly PaletteSwatch[] = [
  { id: 'signal', name: 'Signal', color: 'var(--palette-signal-500)' },
  { id: 'amber', name: 'Amber', color: 'var(--palette-amber-300)' },
  { id: 'jade', name: 'Jade', color: 'var(--palette-green-500)' },
  { id: 'crimson', name: 'Crimson', color: 'var(--palette-red-500)' },
  { id: 'stone', name: 'Stone', color: 'var(--palette-gray-500)' },
  { id: 'ink', name: 'Ink', color: 'var(--palette-gray-900)' },
];

let nextSwatchId = 0;

/**
 * Constrained palette swatch picker (L2-215): implements a WAI-ARIA radiogroup with visible
 * swatch name readout, roving tabindex, arrow/Home/End navigation skipping disabled swatches
 * and high-contrast selection + focus indicators.
 */
@Component({
  selector: 'tutti-swatch-picker',
  templateUrl: './swatch-picker.html',
  styleUrl: './swatch-picker.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SwatchPicker {
  protected readonly labelId = `tutti-swatch-picker-${++nextSwatchId}-label`;

  readonly swatches = input.required<readonly PaletteSwatch[]>();
  readonly value = model<string | null>(null);
  readonly label = input<string>('Colour palette');
  readonly allowClear = input(false, { transform: booleanAttribute });
  readonly clearLabel = input<string>('Inherited');
  readonly disabled = input(false, { transform: booleanAttribute });

  private readonly buttons = viewChildren<ElementRef<HTMLButtonElement>>('option');

  protected readonly selectedName = computed(() => {
    const current = this.value();
    if (current === null) return this.allowClear() ? this.clearLabel() : 'None';
    return this.swatches().find((s) => s.id === current)?.name ?? current;
  });

  /** ID of the option that holds tabindex="0" (the active enabled option, or first enabled option). */
  protected readonly activeOptionKey = computed<string | null>(() => {
    const current = this.value();
    const list = this.swatches();
    if (current !== null && list.some((s) => s.id === current && !s.disabled)) {
      return current;
    }
    if (current === null && this.allowClear()) {
      return '__clear__';
    }
    const firstEnabled = list.find((s) => !s.disabled);
    if (firstEnabled) return firstEnabled.id;
    return this.allowClear() ? '__clear__' : null;
  });

  protected select(id: string | null, itemDisabled = false): void {
    if (this.disabled() || itemDisabled) return;
    this.value.set(id);
  }

  protected onKeydown(event: KeyboardEvent, currentKey: string): void {
    if (this.disabled()) return;
    const keys = this.enabledKeys();
    if (keys.length === 0) return;
    const idx = keys.indexOf(currentKey);
    let targetIndex = -1;

    switch (event.key) {
      case 'ArrowRight':
      case 'ArrowDown':
        targetIndex = idx < 0 ? 0 : (idx + 1) % keys.length;
        break;
      case 'ArrowLeft':
      case 'ArrowUp':
        targetIndex = idx < 0 ? keys.length - 1 : (idx - 1 + keys.length) % keys.length;
        break;
      case 'Home':
        targetIndex = 0;
        break;
      case 'End':
        targetIndex = keys.length - 1;
        break;
      default:
        return;
    }

    event.preventDefault();
    const nextKey = keys[targetIndex];
    this.value.set(nextKey === '__clear__' ? null : nextKey);
    const btn = this.buttons().find((b) => b.nativeElement.dataset['swatchKey'] === nextKey);
    btn?.nativeElement.focus();
  }

  private enabledKeys(): string[] {
    const keys = this.swatches()
      .filter((s) => !s.disabled)
      .map((s) => s.id);
    if (this.allowClear()) keys.push('__clear__');
    return keys;
  }
}
