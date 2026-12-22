// Acceptance tests for L2-220, L2-055 and L2-056
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import {
  TimeConductor,
  ClockView,
  TimerView,
  type TimeSource,
  type TimeBounds,
} from '@tutti/components';

class ManualClock implements TimeSource {
  value = Date.UTC(2026, 6, 13, 18, 22, 4);
  listeners = new Set<(ms: number) => void>();
  now = () => this.value;
  subscribe(tick: (ms: number) => void) {
    this.listeners.add(tick);
    return () => this.listeners.delete(tick);
  }
  advance(ms: number) {
    this.value += ms;
    this.listeners.forEach((tick) => tick(this.value));
  }
}

@Component({
  imports: [TimeConductor, ClockView, TimerView],
  template: `
    <tutti-time-conductor [source]="source()" [(bounds)]="range" />
    <tutti-clock-view
      [source]="source()"
      [zone]="zone()"
      [hourFormat]="hours"
      [showSeconds]="seconds"
    />
    <tutti-timer-view [source]="source()" [durationMs]="duration" (action)="actions.push($event)" />
  `,
})
class Dashboard {
  source = signal(new ManualClock());
  range = signal<TimeBounds | null>(null);
  zone = signal<'local' | 'UTC'>('UTC');
  hours: 12 | 24 = 24;
  seconds = true;
  duration: number | null = null;
  actions: string[] = [];
}

function setup() {
  const fixture = TestBed.createComponent(Dashboard);
  const host = fixture.componentInstance;
  const render = () => {
    fixture.detectChanges();
  };
  render();
  const root: HTMLElement = fixture.nativeElement;
  function click(name: string) {
    Array.from(root.querySelectorAll('button'))
      .find((b) => b.textContent?.trim() === name)!
      .click();
    render();
  }
  return { fixture, host, root, render, click, clock: host.source() };
}

it('disconnects fixed time, validates both UTC bounds and returns to current live time', () => {
  const { root, clock, host, render, click } = setup();
  const bar = root.querySelector('tutti-time-conductor')!;
  expect(bar.textContent).toContain('2026-07-13 18:22:04 UTC');
  const live = bar.querySelector('button')!;
  live.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight' }));
  render();
  expect(clock.listeners.size).toBe(2);
  const [start, end] = bar.querySelectorAll('input');
  expect(start.value).toBe('2026-07-13 17:52:04.000');
  const edit = (value: string) => {
    end.value = value;
    end.dispatchEvent(new Event('input'));
    render();
    click('Apply');
  };
  edit('2026-02-30 12:00:00.000');
  expect(end.getAttribute('aria-invalid')).toBe('true');
  edit(start.value);
  expect(bar.textContent).toContain('End must be after start.');
  expect(host.range()).toBeNull();
  edit('2026-07-13 18:22:04.000');
  expect(host.range()).toEqual({ start: clock.value - 1800000, end: clock.value });
  clock.advance(4000);
  render();
  expect(end.value).toContain('18:22:04');
  click('Live');
  expect(host.range()).toBeNull();
  expect(bar.textContent).toContain('18:22:08 UTC');
});

it('formats the supplied clock and cleans up replaced and removed sources', () => {
  const { fixture, root, host, clock, render } = setup();
  const view = root.querySelector('tutti-clock-view')!;
  expect(view.textContent).toContain('18:22:04 UTC');
  host.hours = 12;
  host.seconds = false;
  host.source.set(new ManualClock());
  host.source().value = 0;
  render();
  expect(view.textContent).toContain('12:00 AM UTC');
  expect(clock.listeners.size).toBe(0);
  host.source().advance(43200000);
  render();
  expect(view.textContent).toContain('12:00 PM UTC');
  fixture.destroy();
  expect(host.source().listeners.size).toBe(0);
});

for (const remaining of [false, true]) {
  it(
    'runs, freezes, resumes, restarts and resets ' +
      (remaining ? 'remaining' : 'elapsed') +
      ' time',
    () => {
      const { clock, host, root, click, render } = setup();
      host.duration = remaining ? 3000 : null;
      render();
      const value = () => root.querySelector('[role=timer]')!.textContent;
      click('Start');
      clock.advance(2000);
      click('Pause');
      clock.advance(9000);
      render();
      expect(value()).toBe(remaining ? '00:00:01' : '00:00:02');
      click('Start');
      clock.advance(3000);
      render();
      expect(value()).toBe(remaining ? '−00:00:02' : '00:00:05');
      click('Restart');
      clock.advance(1000);
      render();
      expect(value()).toBe(remaining ? '00:00:02' : '00:00:01');
      click('Stop');
      expect(value()).toBe(remaining ? '00:00:03' : '00:00:00');
      expect(host.actions).toEqual(['start', 'pause', 'start', 'restart', 'stop']);
    },
  );
}

it('reflects host bounds and local time independently', () => {
  const { host, clock, root, render } = setup();
  host.range.set({ start: 0, end: 1234 });
  host.zone.set('local');
  render();
  const fields = root.querySelectorAll('input');
  expect(fields[0].value).toBe('1970-01-01 00:00:00.000');
  expect(fields[1].value).toBe('1970-01-01 00:00:01.234');
  const local = new Date(clock.value).toTimeString().slice(0, 8);
  expect(root.querySelector('tutti-clock-view')!.textContent).toContain(local + ' local');
  host.range.set(null);
  render();
  expect(root.querySelectorAll('input')).toHaveLength(0);
  expect(clock.listeners.size).toBe(3);
});
