import { ChangeDetectionStrategy, Component, model } from '@angular/core';
import { FormField } from '../form-field/form-field';
import { NumberField } from '../number-field/number-field';
import { Select, type SelectOption } from '../select/select';
import type { GaugeBoundMode, GaugeForm, GaugeOptions } from '../gauge-view/gauge-view';

/** Inspector for editing GaugeView form, bound mode, bounds and thresholds (L2-226). */
@Component({
  selector: 'tutti-gauge-options-inspector',
  imports: [FormField, NumberField, Select],
  templateUrl: './gauge-options-inspector.html',
  styleUrl: './gauge-options-inspector.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GaugeOptionsInspector {
  readonly options = model.required<GaugeOptions>();

  protected readonly forms: readonly SelectOption[] = [
    { value: 'dial-filled', label: 'Filled dial' },
    { value: 'dial-needle', label: 'Needle dial' },
    { value: 'meter-vertical', label: 'Vertical meter' },
    { value: 'meter-inverted', label: 'Inverted meter' },
    { value: 'meter-horizontal', label: 'Horizontal meter (Tutti Meter)' },
  ];

  protected readonly boundModes: readonly SelectOption[] = [
    { value: 'fixed', label: 'Fixed bounds' },
    { value: 'auto', label: 'Auto-expand bounds' },
  ];

  protected patch(update: Partial<GaugeOptions>): void {
    this.options.update((o) => ({ ...o, ...update }));
  }

  protected setForm(value: string): void {
    this.patch({ form: value as GaugeForm });
  }

  protected setBoundMode(value: string): void {
    this.patch({ boundMode: value as GaugeBoundMode });
  }

  protected setMin(value: number | null): void {
    if (value !== null) this.patch({ min: value });
  }

  protected setMax(value: number | null): void {
    if (value !== null) this.patch({ max: value });
  }
}
