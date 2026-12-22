// L2-217 AC1–3, L2-055, L2-056
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import {
  AppFrame,
  TopBar,
  Toolbar,
  Panel,
  Tabs,
  Dialog,
  SplitWorkspace,
  StatusStrip,
  type StatusEntry,
} from '@tutti/components';

@Component({
  imports: [AppFrame, TopBar, Toolbar, Panel, Tabs, Dialog, SplitWorkspace, StatusStrip],
  templateUrl: './workspace-fixture.html',
})
class Host {
  nav = 264;
  inspector = 300;
  entries = signal<readonly StatusEntry[]>([
    { id: 'peers', priority: 2, label: '3 peers' },
    { id: 'network', priority: 1, label: 'Connected' },
    { id: 'sync', priority: 2, label: 'Synced' },
  ]);
  about = false;
}

describe('L2-217 split workspace', () => {
  afterEach(() => vi.unstubAllGlobals());
  for (const theme of ['light', 'dark'])
    it('keeps regions and widths across stacking in ' + theme, async () => {
      let resize!: (width: number) => void;
      const disconnect = vi.fn();
      vi.stubGlobal(
        'ResizeObserver',
        class {
          constructor(callback: Function) {
            resize = (width) => callback([{ contentRect: { width } }]);
          }
          observe() {}
          disconnect = disconnect;
        },
      );
      const f = TestBed.createComponent(Host);
      const host = f.componentInstance;
      const el: HTMLElement = f.nativeElement;
      el.dataset['theme'] = theme;
      await f.whenStable();
      resize(992);
      await f.whenStable();
      const handles = () => Array.from(el.querySelectorAll<HTMLElement>('tutti-splitter'));
      const [left, right] = handles();
      const key = async (element: HTMLElement, key: string) => {
        element.focus();
        element.dispatchEvent(new KeyboardEvent('keydown', { key }));
        await f.whenStable();
        expect(document.activeElement).toBe(element);
      };
      await key(left, 'ArrowRight');
      await key(right, 'ArrowRight');
      expect([host.nav, host.inspector]).toEqual([272, 292]);
      await key(right, 'Home');
      expect(host.inspector).toBe(360);
      right.setPointerCapture = vi.fn();
      for (const [type, clientX] of [
        ['pointerdown', 500],
        ['pointermove', 540],
        ['pointerup', 540],
      ] as const)
        right.dispatchEvent(new PointerEvent(type, { pointerId: 1, clientX }));
      await f.whenStable();
      expect(host.inspector).toBe(320);
      const panel = el.querySelector('[tutti-panel]');
      resize(320);
      await f.whenStable();
      expect(handles()).toHaveLength(0);
      expect(el.querySelector('[tutti-panel]')).toBe(panel);
      expect(el.textContent).toContain('Build preview');
      expect(el.querySelector('tutti-tabs')?.textContent).toContain('Details');
      expect(el.querySelector('tutti-lockup')).toBeTruthy();
      const labels = () =>
        Array.from(el.querySelectorAll('[role=status] li'), (li) => li.textContent);
      expect(labels()).toEqual(['Connected', '3 peers', 'Synced']);
      expect(host.entries()[0].id).toBe('peers');
      host.entries.set([]);
      await f.whenStable();
      expect(el.querySelector('tutti-status-strip [role=status]')).toBeNull();
      resize(1440);
      await f.whenStable();
      expect(handles().map((h) => h.getAttribute('aria-valuenow'))).toEqual(['272', '1120']);
      el.querySelector<HTMLButtonElement>('tutti-toolbar button')!.click();
      await f.whenStable();
      expect(el.querySelector('[role=dialog]')?.textContent).toContain('Licences');
      f.destroy();
      expect(disconnect).toHaveBeenCalled();
    });
});
