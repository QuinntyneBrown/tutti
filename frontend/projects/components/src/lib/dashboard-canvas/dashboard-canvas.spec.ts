// Traces to: L2-228 AC1–4, L2-055, L2-056
import { Component, input } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import {
  DashboardCanvas,
  type DashboardFrame,
  type BrowseObject,
  type ObjectView,
} from '@tutti/components';

const destroy = vi.fn();
@Component({ template: 'Running {{ object().id }}' })
class JobView implements ObjectView {
  readonly object = input.required<BrowseObject>();
  ngOnDestroy() {
    destroy();
  }
}

function setup() {
  const frame: DashboardFrame = {
    id: 'first',
    object: { id: '42', label: 'Jobs', type: 'job' },
    x: 1,
    y: 1,
    width: 6,
    height: 5,
    accent: true,
  };
  const f = TestBed.createComponent(DashboardCanvas);
  const load = (layout: readonly DashboardFrame[]) => {
    f.componentRef.setInput('layout', layout);
    f.detectChanges();
  };
  f.componentRef.setInput('views', new Map([['job', JobView]]));
  load([frame]);
  const element = (selector: string) => f.nativeElement.querySelector(selector) as HTMLElement;
  const key = (selector: string, key: string) => {
    element(selector).dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true }));
    f.detectChanges();
  };
  const commit = vi.fn();
  f.componentInstance.commit.subscribe(commit);
  return { f, frame, load, element, key, commit };
}

const move = '.dashboard__move';
const resize = '.dashboard__resize';
const save = 'button[variant="primary"]';

it('mounts the registered object, styles the frame and releases removed views', () => {
  const { frame, element, load } = setup();
  expect(element('.dashboard__frame--accent').textContent).toContain('Running 42');
  destroy.mockClear();
  load([{ ...frame, id: 'other', object: { ...frame.object, type: 'missing' } }]);
  expect(destroy).toHaveBeenCalledOnce();
  expect(element('article').textContent).toContain('View unavailable');
  load([]);
  expect(element('.dashboard').textContent).toContain('No views');
});

it('selects, reviews, cancels and reloads a detached host commit', () => {
  const { f, frame, element, load, key, commit } = setup();
  const selected = vi.fn(),
    cancelled = vi.fn();
  f.componentInstance.selected.subscribe(selected);
  f.componentInstance.cancelled.subscribe(cancelled);
  element(move).click();
  expect(selected).toHaveBeenCalledWith('first');
  key(move, 'ArrowRight');
  key(resize, 'ArrowDown');
  expect(element('.dashboard__status').textContent).toContain('3, 2 · 6 × 6');
  element('.dashboard__actions button').click();
  f.detectChanges();
  expect(cancelled).toHaveBeenCalledOnce();
  expect(element(save).hasAttribute('disabled')).toBe(true);
  expect(commit).not.toHaveBeenCalled();
  key(move, 'ArrowLeft');
  key(resize, 'ArrowUp');
  element(save).click();
  const saved = commit.mock.calls[0][0];
  expect(saved).toEqual([{ ...frame, x: 0, height: 4 }]);
  expect(saved[0].object).not.toBe(frame.object);
  expect(frame.x).toBe(1);
  key(move, 'ArrowDown');
  load(JSON.parse(JSON.stringify(saved)));
  expect(element('article').style.gridArea).toBe('2 / 1 / span 4 / span 6');
  expect(element(save).hasAttribute('disabled')).toBe(true);
});

it('constrains pointer edits and rolls back interrupted gestures, including stale events after reload', () => {
  const { f, element, frame, load, commit } = setup();
  const grid = element('.dashboard__grid');
  vi.spyOn(grid, 'getBoundingClientRect').mockReturnValue(new DOMRect(0, 0, 480, 432));
  function drag(selector: string, x: number, y: number, end = 'pointerup') {
    const handle = element(selector);
    handle.setPointerCapture = vi.fn();
    for (const type of ['pointerdown', 'pointermove', end]) {
      handle.dispatchEvent(
        new PointerEvent(type, {
          pointerId: 2,
          bubbles: true,
          clientX: type === 'pointerdown' ? 0 : x,
          clientY: type === 'pointerdown' ? 0 : y,
        }),
      );
      f.detectChanges();
    }
  }
  drag(move, 4000, 4000, 'pointercancel');
  expect(element(save).hasAttribute('disabled')).toBe(true);
  drag(move, 4000, 4000);
  drag(resize, -500, -500);
  element(save).click();
  expect(commit).toHaveBeenCalledWith([{ ...frame, x: 6, y: 7, width: 3, height: 3 }]);
  drag(move, -4000, -4000);
  drag(resize, 4000, 4000);
  element(save).click();
  expect(commit).toHaveBeenLastCalledWith([{ ...frame, x: 0, y: 0, width: 12, height: 12 }]);
  drag(resize, -40, -36, 'pointermove');
  load([frame]);
  element(resize).dispatchEvent(
    new PointerEvent('pointermove', { pointerId: 2, clientX: 80, bubbles: true }),
  );
  f.detectChanges();
  expect(element(save).hasAttribute('disabled')).toBe(true);
});

it('accumulates rapid key repeats before the next render and stops at the boundary', () => {
  const { f, element, commit } = setup();
  const handle = element(move);
  for (let count = 0; count < 10; count++)
    handle.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight' }));
  f.detectChanges();
  element(save).click();
  expect(commit.mock.calls[0][0][0].x).toBe(6);
});
