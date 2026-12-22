import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { ImageryAnnotation, ImageryRegionDraft } from '../imagery/imagery-model';

@Component({
  selector: 'tutti-annotations-layer',
  standalone: true,
  templateUrl: './annotations-layer.html',
  styleUrl: './annotations-layer.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AnnotationsLayer {
  readonly frameId = input.required<string>();
  readonly annotations = input<readonly ImageryAnnotation[]>([]);
  readonly selectedAnnotationId = input<string | null>(null);
  readonly restricted = input<boolean>(false);

  readonly selectedAnnotationIdChange = output<string | null>();
  readonly regionCreate = output<ImageryRegionDraft>();

  select(id: string): void {
    this.selectedAnnotationIdChange.emit(id);
  }

  addQuickRegion(): void {
    if (this.restricted()) return;
    this.regionCreate.emit({
      frameId: this.frameId(),
      x: 25,
      y: 25,
      width: 30,
      height: 30,
    });
  }
}
