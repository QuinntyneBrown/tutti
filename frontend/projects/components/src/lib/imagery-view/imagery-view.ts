import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { AnnotationsLayer } from '../annotations-layer/annotations-layer';
import { Compass } from '../compass/compass';
import { ImageryTimeView } from '../imagery-time-view/imagery-time-view';
import {
  ImageryAnnotation,
  ImageryFrame,
  ImageryRegionDraft,
  sortImageryFrames,
} from '../imagery/imagery-model';
import { RangeSlider } from '../range-slider/range-slider';

@Component({
  selector: 'tutti-imagery-view',
  standalone: true,
  imports: [ImageryTimeView, AnnotationsLayer, Compass, RangeSlider],
  templateUrl: './imagery-view.html',
  styleUrl: './imagery-view.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ImageryView {
  readonly frames = input<readonly ImageryFrame[]>([]);
  readonly selectedFrameId = input<string | null>(null);
  readonly annotations = input<readonly ImageryAnnotation[]>([]);
  readonly selectedAnnotationId = input<string | null>(null);
  readonly restricted = input<boolean>(false);

  readonly selectedFrameIdChange = output<string>();
  readonly selectedAnnotationIdChange = output<string | null>();
  readonly regionCreate = output<ImageryRegionDraft>();

  readonly zoom = signal(1);
  readonly panX = signal(0);
  readonly panY = signal(0);
  readonly brightness = signal(100);
  readonly contrast = signal(100);
  readonly imageLoadError = signal(false);

  readonly sortedFrames = computed(() => sortImageryFrames(this.frames()));

  readonly activeFrame = computed<ImageryFrame | null>(() => {
    const list = this.sortedFrames();
    if (list.length === 0) return null;
    const id = this.selectedFrameId();
    return list.find((f) => f.id === id) ?? list[list.length - 1];
  });

  readonly activeAnnotations = computed(() => {
    const frame = this.activeFrame();
    if (!frame) return [];
    return this.annotations().filter((a) => a.frameId === frame.id);
  });

  readonly stageTransform = computed(
    () => `translate(${this.panX()}px, ${this.panY()}px) scale(${this.zoom()})`,
  );

  readonly imageFilter = computed(
    () => `brightness(${this.brightness()}%) contrast(${this.contrast()}%)`,
  );

  readonly zoomPercent = computed(() => Math.round(this.zoom() * 100));

  zoomIn(): void {
    if (this.restricted()) return;
    this.zoom.update((z) => Math.min(4, Math.round((z + 0.5) * 100) / 100));
  }

  zoomOut(): void {
    if (this.restricted()) return;
    this.zoom.update((z) => Math.max(1, Math.round((z - 0.5) * 100) / 100));
  }

  pan(dx: number, dy: number): void {
    if (this.restricted()) return;
    this.panX.update((x) => Math.max(-240, Math.min(240, x + dx)));
    this.panY.update((y) => Math.max(-240, Math.min(240, y + dy)));
  }

  resetViewport(): void {
    if (this.restricted()) return;
    this.zoom.set(1);
    this.panX.set(0);
    this.panY.set(0);
    this.brightness.set(100);
    this.contrast.set(100);
  }

  onSelectFrame(id: string): void {
    this.imageLoadError.set(false);
    this.selectedFrameIdChange.emit(id);
  }

  addRegion(): void {
    const frame = this.activeFrame();
    if (!frame || this.restricted()) return;
    this.regionCreate.emit({
      frameId: frame.id,
      x: 20,
      y: 20,
      width: 25,
      height: 25,
    });
  }
}
