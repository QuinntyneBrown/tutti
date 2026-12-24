// Traces to: L2-268 AC2, AC4, AC6; L2-217 (the vertical grip stays as it was)
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import { Splitter } from './splitter';

@Component({
  imports: [Splitter],
  templateUrl: './splitter.spec.host.html',
})
class Host {
  size = 200;
  height = 200;
  restored = 0;
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const [columns, rows] = Array.from(
    (fixture.nativeElement as HTMLElement).querySelectorAll<HTMLElement>('tutti-splitter'),
  );
  return { fixture, host: fixture.componentInstance, columns, rows };
}

const press = (el: HTMLElement, key: string) => el.dispatchEvent(new KeyboardEvent('keydown', { key }));

describe('Splitter', () => {
  it('stays a vertical separator with a grip unless told otherwise', async () => {
    const { columns, host } = await render();
    expect(columns.getAttribute('aria-orientation')).toBe('vertical');
    expect(columns.classList).not.toContain('splitter--line');
    press(columns, 'ArrowDown');
    expect(host.size).toBe(200);
    press(columns, 'ArrowLeft');
    expect(host.size).toBe(192);
  });

  it('resizes rows with up, down, Home and End as a horizontal line', async () => {
    const { rows, host } = await render();
    expect(rows.getAttribute('aria-orientation')).toBe('horizontal');
    expect(rows.classList).toContain('splitter--line');
    expect(rows.classList).toContain('splitter--horizontal');
    expect(rows.getAttribute('aria-label')).toBe('Resize rows');
    expect(rows.getAttribute('aria-valuenow')).toBe('200');
    press(rows, 'ArrowLeft');
    expect(host.height).toBe(200);
    press(rows, 'ArrowUp');
    expect(host.height).toBe(192);
    press(rows, 'ArrowDown');
    expect(host.height).toBe(200);
    press(rows, 'Home');
    expect(host.height).toBe(100);
    press(rows, 'End');
    expect(host.height).toBe(300);
  });

  it('drags up and down, marks the drag and selects no text', async () => {
    const { fixture, rows, host } = await render();
    rows.setPointerCapture = vi.fn();
    const down = new PointerEvent('pointerdown', { pointerId: 1, clientY: 500, cancelable: true });
    rows.dispatchEvent(down);
    fixture.detectChanges();
    expect(down.defaultPrevented).toBe(true);
    expect(rows.classList).toContain('splitter--dragging');
    rows.dispatchEvent(new PointerEvent('pointermove', { pointerId: 1, clientY: 460 }));
    expect(host.height).toBe(160);
    rows.dispatchEvent(new PointerEvent('pointerup', { pointerId: 1, clientY: 460 }));
    fixture.detectChanges();
    expect(rows.classList).not.toContain('splitter--dragging');
  });

  it('asks for the default size on double-click', async () => {
    const { rows, host } = await render();
    rows.dispatchEvent(new MouseEvent('dblclick'));
    expect(host.restored).toBe(1);
  });
});
