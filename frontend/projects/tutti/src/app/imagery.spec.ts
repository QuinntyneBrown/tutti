import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import {
  ImageryAnnotation,
  ImageryFrame,
  ImageryRegionDraft,
  ImageryView,
} from '@tutti/components';

const SAMPLE_SVG = 'data:image/svg+xml;utf8,<svg xmlns="http://www.w3.org/2000/svg" width="200" height="120"><rect width="200" height="120" fill="%23222"/></svg>';

@Component({
  standalone: true,
  imports: [ImageryView],
  templateUrl: './imagery.spec.host.html',
})
class ImageryHost {
  // Intentionally supplied out of chronological order
  readonly frames = signal<readonly ImageryFrame[]>([
    { id: 'f3', timestamp: 3000, url: SAMPLE_SVG, alt: 'Frame 3', headingDeg: 180, sunAngleDeg: 45 },
    { id: 'f1', timestamp: 1000, url: SAMPLE_SVG, alt: 'Frame 1', headingDeg: 45, sunAngleDeg: 20 },
    { id: 'f2', timestamp: 2000, url: SAMPLE_SVG, alt: 'Frame 2', headingDeg: 90, sunAngleDeg: 30 },
  ]);
  readonly selectedFrameId = signal<string | null>('f1');
  readonly annotations = signal<readonly ImageryAnnotation[]>([
    { id: 'a1', frameId: 'f1', label: 'Solar panel', tag: 'power', x: 20, y: 25, width: 30, height: 35 },
    { id: 'a2', frameId: 'f2', label: 'Antenna', tag: 'comms', x: 50, y: 10, width: 20, height: 20 },
  ]);
  readonly selectedAnnotationId = signal<string | null>(null);
  readonly restricted = signal(false);
  readonly createdRegions = signal<readonly ImageryRegionDraft[]>([]);
}

describe('Image history with annotations and orientation (L2-230)', () => {
  it('sorts out-of-order frames, navigates by keyboard, keeps overlays aligned through zoom/pan/reset, shows compass, honors restricted mode and handles missing imagery', () => {
    TestBed.configureTestingModule({ imports: [ImageryHost] });
    const fixture = TestBed.createComponent(ImageryHost);
    fixture.detectChanges();
    const host = fixture.componentInstance;
    const el: HTMLElement = fixture.nativeElement;

    // Out-of-order frames sort chronologically: f1, f2, f3
    const thumbs = Array.from(el.querySelectorAll<HTMLButtonElement>('[data-imagery-thumb]'));
    expect(thumbs.map((b) => b.dataset['imageryThumb'])).toEqual(['f1', 'f2', 'f3']);

    // Compass shows heading in text
    expect(el.querySelector('tutti-compass')?.textContent).toContain('45°');

    // Annotation for active frame f1 is rendered inside the transformed stage and selectable
    const stage = el.querySelector<HTMLElement>('[data-imagery-stage]')!;
    const regionBtn = stage.querySelector<HTMLButtonElement>('[data-annotation-id="a1"]')!;
    expect(regionBtn).not.toBeNull();
    regionBtn.click();
    fixture.detectChanges();
    expect(host.selectedAnnotationId()).toBe('a1');

    // Zoom in and pan -> stage transform updates while keeping img and annotations inside same stage
    el.querySelector<HTMLButtonElement>('[data-zoom-in]')!.click();
    el.querySelector<HTMLButtonElement>('[data-pan-right]')!.click();
    fixture.detectChanges();
    expect(stage.style.transform).toContain('scale(');
    expect(stage.contains(el.querySelector('tutti-annotations-layer'))).toBe(true);
    expect(el.querySelector('[data-viewport-indicator]')?.textContent).toContain('150%');

    // Reset restores 100% zoom and 0 pan
    el.querySelector<HTMLButtonElement>('[data-zoom-reset]')!.click();
    fixture.detectChanges();
    expect(el.querySelector('[data-viewport-indicator]')?.textContent).toContain('100%');

    // Keyboard navigation on thumbnail strip moves to next frame (f2)
    thumbs[0].dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true }));
    fixture.detectChanges();
    expect(host.selectedFrameId()).toBe('f2');
    expect(el.querySelector('tutti-compass')?.textContent).toContain('90°');

    // Restricted mode disables zoom/pan and region creation
    host.restricted.set(true);
    fixture.detectChanges();
    expect(el.querySelector<HTMLButtonElement>('[data-zoom-in]')!.disabled).toBe(true);

    // Missing imagery renders explicit empty message cleanly
    host.frames.set([]);
    fixture.detectChanges();
    expect(el.textContent).toContain('No imagery available');
  });
});
