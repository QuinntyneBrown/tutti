// L2-216 AC1–3, L2-055, L2-056
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import {
  ObjectTree,
  Selectable,
  Splitter,
  type TreeNode,
  type TreeSelection,
  type TreeActions,
} from '@tutti/components';

@Component({
  imports: [ObjectTree, Selectable, Splitter],
  templateUrl: './object-tree.spec.host.html',
})
class Host {
  roots = ['Studio', 'Archive'].map((id) => ({ id, label: id, branch: true }));
  load = vi
    .fn<(path: readonly string[]) => Promise<readonly TreeNode[]>>()
    .mockResolvedValue([{ id: '42', label: 'job-42' }]);
  path: readonly string[] = [];
  opened: readonly string[] = [];
  menu?: TreeActions;
  request?: TreeSelection;
  revision = signal(0);
  size = 280;
}

async function setup() {
  const f = TestBed.createComponent(Host);
  await f.whenStable();
  const el: HTMLElement = f.nativeElement;
  const rows = () => Array.from(el.querySelectorAll<HTMLElement>('[role=treeitem]'));
  const key = async (row: HTMLElement, key: string) => {
    row.dispatchEvent(
      new KeyboardEvent('keydown', { key, bubbles: true, shiftKey: key === 'F10' }),
    );
    await f.whenStable();
  };
  return { f, el, host: f.componentInstance, rows, key };
}

describe('L2-216 object navigation', () => {
  it('distinguishes repeated leaves, emits host actions and keeps focus across refresh', async () => {
    const { f, el, host, rows, key } = await setup();
    await key(rows()[0], 'ArrowRight');
    await key(rows()[2], 'ArrowRight');
    expect(host.load).toHaveBeenCalledWith(['Archive']);
    await key(rows()[2], 'ArrowDown');
    await key(rows()[3], 'Enter');
    expect(host.path).toEqual(['Archive', '42']);
    expect(host.opened).toEqual(host.path);
    expect(rows().map((r) => r.ariaSelected)).toEqual(['false', 'false', 'false', 'true']);
    await key(rows()[3], 'F10');
    expect(host.menu?.path).toEqual(host.path);
    host.revision.update((n) => n + 1);
    await f.whenStable();
    expect(host.load).toHaveBeenCalledTimes(4);
    expect(document.activeElement).toBe(rows()[3]);
    rows()[1].dispatchEvent(new MouseEvent('contextmenu', { clientX: 30, clientY: 15 }));
    expect(host.menu).toEqual({ path: ['Studio', '42'], x: 30, y: 15 });
    host.opened = [];
    el.querySelector('button')!.click();
    expect(host.opened).toEqual(['Archive', '42']);
    el.querySelector('button')!.dispatchEvent(new MouseEvent('click', { metaKey: true }));
    expect(host.request).toEqual({ path: host.path, additive: true });
    rows()[1].click();
    expect(host.path).toEqual(['Studio', '42']);
  });

  it('shows pending and empty, ignores stale data and retries failures', async () => {
    const { f, el, host, rows, key } = await setup();
    let finish!: (nodes: TreeNode[]) => void;
    host.load
      .mockReturnValueOnce(new Promise((resolve) => (finish = resolve)))
      .mockResolvedValueOnce([]);
    await key(rows()[0], 'ArrowRight');
    expect(el.textContent).toContain('Loading');
    host.revision.update((n) => n + 1);
    await f.whenStable();
    finish([{ id: 'old', label: 'Old' }]);
    await f.whenStable();
    expect(el.textContent).toContain('No objects');
    expect(el.textContent).not.toContain('Old');
    host.load.mockRejectedValueOnce(new Error());
    await key(rows()[1], 'ArrowRight');
    expect(el.textContent).toContain('Could not load');
    await key(rows()[1], 'ArrowLeft');
    await key(rows()[1], 'ArrowRight');
    expect(rows()).toHaveLength(3);
  });

  it('bounds keyboard and captured pointer movement', async () => {
    const { el, host, key } = await setup();
    const bar = el.querySelector<HTMLElement>('[role=separator]')!;
    bar.focus();
    await key(bar, 'Home');
    expect(host.size).toBe(160);
    await key(bar, 'ArrowRight');
    expect(host.size).toBe(168);
    await key(bar, 'End');
    expect(bar.getAttribute('aria-valuenow')).toBe('360');
    bar.setPointerCapture = vi.fn();
    const send = (type: string, x: number) =>
      bar.dispatchEvent(new PointerEvent(type, { pointerId: 5, clientX: x }));
    send('pointerdown', 300);
    send('pointermove', 250);
    expect(host.size).toBe(310);
    send('pointermove', 0);
    send('pointerup', 0);
    send('pointermove', 500);
    expect(host.size).toBe(160);
    expect(document.activeElement).toBe(bar);
  });
});
