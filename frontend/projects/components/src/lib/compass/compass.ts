import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { formatCardinal } from '../imagery/imagery-model';

@Component({
  selector: 'tutti-compass',
  standalone: true,
  templateUrl: './compass.html',
  styleUrl: './compass.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Compass {
  readonly headingDeg = input<number | null>(null);
  readonly sunAngleDeg = input<number | null>(null);

  readonly normalizedHeading = computed(() => {
    const h = this.headingDeg();
    if (h === null || !Number.isFinite(h)) return null;
    return Math.round(((h % 360) + 360) % 360);
  });

  readonly cardinal = computed(() => {
    const h = this.normalizedHeading();
    return h === null ? '—' : formatCardinal(h);
  });

  readonly headingTransform = computed(() => {
    const h = this.normalizedHeading() ?? 0;
    return `rotate(${h} 32 32)`;
  });

  readonly sunTransform = computed(() => {
    const s = this.sunAngleDeg();
    if (s === null || !Number.isFinite(s)) return null;
    return `rotate(${((s % 360) + 360) % 360} 32 32)`;
  });
}
