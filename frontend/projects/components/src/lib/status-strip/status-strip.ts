import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export interface StatusEntry {
  readonly id: string;
  readonly label: string;
  readonly priority: number;
}

@Component({
  selector: 'tutti-status-strip',
  templateUrl: './status-strip.html',
  styleUrl: './status-strip.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StatusStrip {
  readonly entries = input.required<readonly StatusEntry[]>();
  protected readonly ordered = computed(() =>
    [...this.entries()].sort((a, b) => a.priority - b.priority),
  );
}
