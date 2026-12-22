import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  ElementRef,
  inject,
  model,
  signal,
} from '@angular/core';
import { Splitter } from '../splitter/splitter';

@Component({
  selector: 'tutti-split-workspace',
  imports: [Splitter],
  templateUrl: './split-workspace.html',
  styleUrl: './split-workspace.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SplitWorkspace {
  readonly navigationWidth = model(264);
  readonly inspectorWidth = model(300);
  protected readonly min = 160;
  protected readonly max = 360;
  protected readonly available = signal(0);
  protected readonly wide = computed(() => this.available() >= 992);
  protected readonly navigation = computed(() => this.clamp(this.navigationWidth()));
  protected readonly inspector = computed(() => this.clamp(this.inspectorWidth()));

  constructor() {
    const host = inject(ElementRef<HTMLElement>);
    const destroy = inject(DestroyRef);
    afterNextRender(() => {
      const observer = new ResizeObserver(([entry]) =>
        this.available.set(Math.floor(entry.contentRect.width)),
      );
      observer.observe(host.nativeElement);
      destroy.onDestroy(() => observer.disconnect());
    });
  }

  private clamp(width: number) {
    return Math.max(this.min, Math.min(this.max, width));
  }
}
