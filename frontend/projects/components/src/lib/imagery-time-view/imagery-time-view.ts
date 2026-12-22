import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { ImageryFrame, sortImageryFrames } from '../imagery/imagery-model';

@Component({
  selector: 'tutti-imagery-time-view',
  standalone: true,
  templateUrl: './imagery-time-view.html',
  styleUrl: './imagery-time-view.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ImageryTimeView {
  readonly frames = input<readonly ImageryFrame[]>([]);
  readonly selectedFrameId = input<string | null>(null);

  readonly selectedFrameIdChange = output<string>();

  readonly sortedFrames = computed(() => sortImageryFrames(this.frames()));

  select(id: string): void {
    this.selectedFrameIdChange.emit(id);
  }

  formatTime(ts: number): string {
    return new Date(ts).toISOString().slice(11, 19);
  }

  onKeydown(index: number, event: KeyboardEvent): void {
    const list = this.sortedFrames();
    if (list.length === 0) return;

    let nextIndex = index;
    if (event.key === 'ArrowRight') nextIndex = Math.min(list.length - 1, index + 1);
    else if (event.key === 'ArrowLeft') nextIndex = Math.max(0, index - 1);
    else if (event.key === 'Home') nextIndex = 0;
    else if (event.key === 'End') nextIndex = list.length - 1;
    else return;

    event.preventDefault();
    this.select(list[nextIndex].id);
  }
}
