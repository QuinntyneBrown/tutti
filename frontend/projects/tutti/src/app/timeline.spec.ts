import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import {
  TimeStripTrack,
  TimeStripView,
  TimelineBounds,
  TimelineMode,
} from '@tutti/components';

const BASE = Date.UTC(2026, 11, 22, 12, 0, 0);

@Component({
  standalone: true,
  imports: [TimeStripView],
  templateUrl: './timeline.spec.host.html',
})
class TimelineHost {
  readonly globalBounds = signal<TimelineBounds>({ start: BASE, end: BASE + 3600_000 });
  readonly independentBounds = signal<TimelineBounds>({ start: BASE, end: BASE + 3600_000 });
  readonly useIndependentBounds = signal(false);
  readonly mode = signal<TimelineMode>('fixed');
  readonly selectedEventId = signal<string | null>(null);
  readonly restricted = signal(false);
  readonly tracks = signal<readonly TimeStripTrack[]>([
    {
      id: 't1',
      label: 'Jobs',
      heightPx: 64,
      events: [
        { id: 'e1', label: 'Build', start: BASE + 900_000, end: BASE + 1800_000, tone: 'info' },
        { id: 'e2', label: 'Deploy', start: BASE + 2700_000, tone: 'success' },
      ],
    },
  ]);
}

describe('Coordinated timeline and event tracks (L2-231)', () => {
  it('aligns axis ticks and events, resizes rows, switches mode, selects events and keeps independent range separate from global range', () => {
    TestBed.configureTestingModule({ imports: [TimelineHost] });
    const fixture = TestBed.createComponent(TimelineHost);
    fixture.detectChanges();
    const host = fixture.componentInstance;
    const el: HTMLElement = fixture.nativeElement;

    // Axis ticks render and event e1 (start = +15m of 60m = 25%) aligns at left: 25%
    expect(el.querySelectorAll('[data-axis-tick]').length).toBe(5);
    const e1 = el.querySelector<HTMLButtonElement>('[data-timeline-event="e1"]')!;
    expect(e1.style.left).toBe('25%');

    // Select event -> updates selectedEventId and feedback
    e1.click();
    fixture.detectChanges();
    expect(host.selectedEventId()).toBe('e1');
    expect(e1.getAttribute('aria-pressed')).toBe('true');

    // Resize row height via keyboard ArrowDown on row resizer (+16px: 64 -> 80)
    const resizer = el.querySelector<HTMLElement>('[data-row-resizer="t1"]')!;
    resizer.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true }));
    fixture.detectChanges();
    expect(host.tracks()[0].heightPx).toBe(80);

    // Switch mode from fixed to realtime
    el.querySelector<HTMLButtonElement>('[data-mode-realtime]')!.click();
    fixture.detectChanges();
    expect(host.mode()).toBe('realtime');

    // Enable independent bounds and zoom in -> independent bounds narrow, global bounds untouched!
    const origGlobal = { ...host.globalBounds() };
    el.querySelector<HTMLInputElement>('[data-independent-toggle]')!.click();
    fixture.detectChanges();
    el.querySelector<HTMLButtonElement>('[data-independent-zoom-in]')!.click();
    fixture.detectChanges();
    expect(host.independentBounds().end - host.independentBounds().start).toBeLessThan(origGlobal.end - origGlobal.start);
    expect(host.globalBounds()).toEqual(origGlobal);

    // Restricted mode disables independent zoom and row resizing
    host.restricted.set(true);
    fixture.detectChanges();
    expect(el.querySelector<HTMLButtonElement>('[data-independent-zoom-in]')!.disabled).toBe(true);
  });
});
