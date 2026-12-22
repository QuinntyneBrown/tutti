import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

export type FlexibleAccent = 'none' | 'signal' | 'success' | 'warning' | 'danger';

export interface FlexibleFrame {
  readonly id: string;
  readonly title: string;
  readonly content?: string;
  readonly accent?: FlexibleAccent;
  readonly noFrame?: boolean;
}

export interface FlexibleContainer {
  readonly id: string;
  readonly sizePercent: number;
  readonly frames: readonly FlexibleFrame[];
}

export interface FlexibleLayoutConfig {
  readonly direction: 'rows' | 'columns';
  readonly containers: readonly FlexibleContainer[];
}

const MIN_PERCENT = 15;
const MAX_PERCENT = 85;
const STEP_PERCENT = 5;

@Component({
  selector: 'tutti-flexible-layout-view',
  standalone: true,
  templateUrl: './flexible-layout-view.html',
  styleUrl: './flexible-layout-view.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FlexibleLayoutView {
  readonly config = input.required<FlexibleLayoutConfig>();
  readonly selectedFrameId = input<string | null>(null);
  readonly editable = input<boolean>(true);

  readonly configChange = output<FlexibleLayoutConfig>();
  readonly selectedFrameIdChange = output<string | null>();

  readonly accents: readonly FlexibleAccent[] = ['none', 'signal', 'success', 'warning', 'danger'];

  selectFrame(id: string): void {
    this.selectedFrameIdChange.emit(id);
  }

  onSplitterKeydown(index: number, event: KeyboardEvent): void {
    const dir = this.config().direction;
    let delta = 0;
    if (dir === 'columns') {
      if (event.key === 'ArrowRight') delta = STEP_PERCENT;
      else if (event.key === 'ArrowLeft') delta = -STEP_PERCENT;
    } else {
      if (event.key === 'ArrowDown') delta = STEP_PERCENT;
      else if (event.key === 'ArrowUp') delta = -STEP_PERCENT;
    }
    if (delta === 0) return;
    event.preventDefault();
    this.adjustSplit(index, delta);
  }

  adjustSplit(index: number, delta: number): void {
    const cfg = this.config();
    const left = cfg.containers[index];
    const right = cfg.containers[index + 1];
    if (!left || !right) return;

    const total = left.sizePercent + right.sizePercent;
    const nextLeft = Math.max(MIN_PERCENT, Math.min(Math.min(MAX_PERCENT, total - MIN_PERCENT), left.sizePercent + delta));
    const nextRight = Math.max(MIN_PERCENT, total - nextLeft);

    const containers = cfg.containers.map((c, i) => {
      if (i === index) return { ...c, sizePercent: nextLeft };
      if (i === index + 1) return { ...c, sizePercent: nextRight };
      return c;
    });
    this.configChange.emit({ ...cfg, containers });
  }

  removeContainer(containerId: string): void {
    const cfg = this.config();
    const remaining = cfg.containers.filter((c) => c.id !== containerId);
    if (remaining.length === 0) {
      this.configChange.emit({ ...cfg, containers: [] });
      this.selectedFrameIdChange.emit(null);
      return;
    }
    const equal = Math.round(100 / remaining.length);
    const normalized = remaining.map((c, idx) => ({
      ...c,
      sizePercent: idx === remaining.length - 1 ? 100 - equal * (remaining.length - 1) : equal,
    }));
    this.configChange.emit({ ...cfg, containers: normalized });
    if (this.selectedFrameId() && !normalized.some((c) => c.frames.some((f) => f.id === this.selectedFrameId()))) {
      this.selectedFrameIdChange.emit(normalized[0]?.frames[0]?.id ?? null);
    }
  }

  setFrameAccent(containerId: string, frameId: string, accent: FlexibleAccent): void {
    const cfg = this.config();
    const containers = cfg.containers.map((c) =>
      c.id !== containerId
        ? c
        : {
            ...c,
            frames: c.frames.map((f) => (f.id === frameId ? { ...f, accent } : f)),
          },
    );
    this.configChange.emit({ ...cfg, containers });
  }
}
