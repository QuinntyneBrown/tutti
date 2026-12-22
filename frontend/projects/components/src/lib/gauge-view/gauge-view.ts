import { ChangeDetectionStrategy, Component, booleanAttribute, computed, input } from '@angular/core';
import { Badge } from '../badge/badge';
import { Meter } from '../meter/meter';

export type GaugeForm =
  | 'dial-filled'
  | 'dial-needle'
  | 'meter-vertical'
  | 'meter-inverted'
  | 'meter-horizontal';

export type GaugeBoundMode = 'fixed' | 'auto';

export interface GaugeOptions {
  readonly form: GaugeForm;
  readonly boundMode: GaugeBoundMode;
  readonly min: number;
  readonly max: number;
  readonly warningLow?: number | null;
  readonly warningHigh?: number | null;
  readonly dangerLow?: number | null;
  readonly dangerHigh?: number | null;
  readonly precision?: number;
}

export const DEFAULT_GAUGE_OPTIONS: GaugeOptions = {
  form: 'dial-filled',
  boundMode: 'fixed',
  min: 0,
  max: 100,
  precision: 1,
};

/**
 * Configurable dial and meter gauge (L2-226): supports filled dials, needle dials, vertical
 * meters, inverted meters and delegates horizontal percentages to unchanged Tutti Meter.
 */
@Component({
  selector: 'tutti-gauge-view',
  imports: [Badge, Meter],
  templateUrl: './gauge-view.html',
  styleUrl: './gauge-view.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GaugeView {
  readonly label = input.required<string>();
  readonly value = input<number | null>(null);
  readonly unit = input<string>('');
  readonly stale = input(false, { transform: booleanAttribute });
  readonly options = input<GaugeOptions>(DEFAULT_GAUGE_OPTIONS);

  protected readonly validValue = computed<number | null>(() => {
    const v = this.value();
    return v !== null && Number.isFinite(v) ? v : null;
  });

  protected readonly bounds = computed(() => {
    const o = this.options();
    let min = Math.min(o.min, o.max);
    let max = Math.max(o.min, o.max);
    const v = this.validValue();
    if (o.boundMode === 'auto' && v !== null) {
      min = Math.min(min, v);
      max = Math.max(max, v);
    }
    if (min === max) max = min + 1;
    return { min, max };
  });

  protected readonly ratio = computed(() => {
    const v = this.validValue();
    if (v === null) return 0;
    const { min, max } = this.bounds();
    return Math.max(0, Math.min(1, (v - min) / (max - min)));
  });

  protected readonly percentage = computed<number | null>(() => {
    if (this.validValue() === null) return null;
    return Math.round(this.ratio() * 100);
  });

  protected readonly outOfRange = computed(() => {
    const v = this.validValue();
    if (v === null || this.options().boundMode === 'auto') return false;
    const { min, max } = this.bounds();
    return v < min || v > max;
  });

  protected readonly limitTone = computed<'neutral' | 'warning' | 'danger'>(() => {
    const v = this.validValue();
    if (v === null) return 'neutral';
    const o = this.options();
    if (
      (o.dangerLow != null && v <= o.dangerLow) ||
      (o.dangerHigh != null && v >= o.dangerHigh) ||
      this.outOfRange()
    ) {
      return 'danger';
    }
    if (
      (o.warningLow != null && v <= o.warningLow) ||
      (o.warningHigh != null && v >= o.warningHigh)
    ) {
      return 'warning';
    }
    return 'neutral';
  });

  protected readonly stateText = computed(() => {
    const v = this.validValue();
    if (v === null) return this.stale() ? 'No reading · Stale' : 'No reading';
    const parts: string[] = [];
    if (this.outOfRange()) parts.push('Out of range');
    const o = this.options();
    if ((o.dangerLow != null && v <= o.dangerLow) || (o.dangerHigh != null && v >= o.dangerHigh)) {
      parts.push('Critical');
    } else if ((o.warningLow != null && v <= o.warningLow) || (o.warningHigh != null && v >= o.warningHigh)) {
      parts.push('Warning');
    } else if (!this.outOfRange()) {
      parts.push('Nominal');
    }
    if (this.stale()) parts.push('Stale');
    return parts.join(' · ');
  });

  protected readonly readout = computed(() => {
    const v = this.validValue();
    if (v === null) return '—';
    const prec = Math.max(0, Math.min(6, Math.round(this.options().precision ?? 1)));
    const formatted = v.toFixed(prec);
    return this.unit() ? `${formatted} ${this.unit()}` : formatted;
  });

  /** Arc end point on the semicircle (cx=90, cy=95, r=70, angle 180deg -> 0deg). */
  protected readonly dialArcPath = computed(() => {
    const r = this.ratio();
    if (r <= 0) return '';
    const angle = Math.PI * (1 - r);
    const x = 90 + 70 * Math.cos(angle);
    const y = 95 - 70 * Math.sin(angle);
    return `M 20 95 A 70 70 0 0 1 ${x.toFixed(1)} ${y.toFixed(1)}`;
  });

  protected readonly needleEnd = computed(() => {
    const angle = Math.PI * (1 - this.ratio());
    return {
      x: (90 + 62 * Math.cos(angle)).toFixed(1),
      y: (95 - 62 * Math.sin(angle)).toFixed(1),
    };
  });

  protected readonly verticalBar = computed(() => {
    const h = Math.round(this.ratio() * 120);
    const inverted = this.options().form === 'meter-inverted';
    return {
      y: inverted ? 10 : 130 - h,
      height: h,
    };
  });
}
