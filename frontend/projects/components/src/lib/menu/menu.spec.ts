// Traces to: L2-056 (keyboard), design system menu page (APG menu button: aria-haspopup, aria-expanded,
// aria-controls; menuitems; arrows wrap, Home/End, type-ahead, Enter runs, Esc returns focus, Tab
// closes; disabled items stay focusable with aria-disabled; danger item after a divider).
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Menu, MenuEntry } from './menu';

@Component({ imports: [Menu], templateUrl: './menu.spec.host.html' })
class Host {
  readonly items: readonly MenuEntry[] = [
    { id: 'rerun', label: 'Re-run', icon: 'refresh-cw' },
    { id: 'copy', label: 'Copy job ID', shortcut: 'C' },
    { id: 'branch', label: 'Open branch', disabled: true },
    { divider: true },
    { id: 'cancel', label: 'Cancel job…', danger: true },
  ];
  readonly chosen: string[] = [];
}

function key(target: Element, k: string) {
  const event = new KeyboardEvent('keydown', { key: k, bubbles: true, cancelable: true });
  target.dispatchEvent(event);
  return event;
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const root = fixture.nativeElement as HTMLElement;
  const trigger = root.querySelector<HTMLButtonElement>('tutti-menu button')!;
  const menu = () => root.querySelector<HTMLElement>('[role="menu"]');
  const items = () => [...root.querySelectorAll<HTMLButtonElement>('[role="menuitem"]')];
  const stable = () => fixture.whenStable();
  return { fixture, root, host: fixture.componentInstance, trigger, menu, items, stable };
}

describe('Menu', () => {
  it('has a closed menu button trigger named for its object', async () => {
    const { root, trigger, menu } = await render();
    expect(root.querySelector('tutti-menu')!.classList).toContain('menu-anchor');
    expect(trigger.getAttribute('aria-label')).toBe('More actions for Fix flaky test');
    expect(trigger.getAttribute('aria-haspopup')).toBe('menu');
    expect(trigger.getAttribute('aria-expanded')).toBe('false');
    expect(trigger.hasAttribute('aria-controls')).toBe(false);
    expect(menu()).toBeNull();
  });

  it('opens on click and focuses the first item; renders items, shortcut, divider, disabled and danger', async () => {
    const { trigger, menu, items, stable } = await render();
    trigger.click();
    await stable();
    const list = menu()!;
    expect(list.classList).toContain('menu');
    expect(list.getAttribute('aria-label')).toBe('Job actions');
    expect(trigger.getAttribute('aria-expanded')).toBe('true');
    expect(trigger.getAttribute('aria-controls')).toBe(list.id);
    const all = items();
    expect(all.map((i) => i.textContent!.trim())).toEqual(['Re-run', 'Copy job ID C', 'Open branch', 'Cancel job…']);
    expect(all[0].classList).toContain('menu__item');
    expect(all[1].querySelector('kbd')!.textContent).toBe('C');
    expect(all[2].getAttribute('aria-disabled')).toBe('true');
    expect(all[3].classList).toContain('menu__item--danger');
    expect(list.querySelector('[role="separator"].menu__divider')).not.toBeNull();
    expect(document.activeElement).toBe(all[0]);
  });

  it('opens from ArrowDown on the first item and from ArrowUp on the last', async () => {
    const { trigger, items, stable } = await render();
    trigger.focus();
    key(trigger, 'ArrowDown');
    await stable();
    expect(document.activeElement).toBe(items()[0]);
    key(document.activeElement!, 'Escape');
    await stable();
    key(trigger, 'ArrowUp');
    await stable();
    expect(document.activeElement).toBe(items()[3]);
  });

  it('moves with arrows (wrapping), Home, End and type-ahead', async () => {
    const { trigger, items, stable } = await render();
    trigger.click();
    await stable();
    const all = items();
    key(all[0], 'ArrowUp');
    expect(document.activeElement).toBe(all[3]);
    key(all[3], 'ArrowDown');
    expect(document.activeElement).toBe(all[0]);
    key(all[0], 'ArrowDown');
    expect(document.activeElement).toBe(all[1]);
    key(all[1], 'ArrowDown');
    expect(document.activeElement).toBe(all[2]);
    key(all[2], 'End');
    expect(document.activeElement).toBe(all[3]);
    key(all[3], 'Home');
    expect(document.activeElement).toBe(all[0]);
    key(all[0], 'c');
    expect(document.activeElement).toBe(all[1]);
    key(all[1], 'c');
    expect(document.activeElement).toBe(all[3]);
  });

  it('runs an item, closes and returns focus to the trigger', async () => {
    const { host, trigger, menu, items, stable } = await render();
    trigger.click();
    await stable();
    items()[3].click();
    await stable();
    expect(host.chosen).toEqual(['cancel']);
    expect(menu()).toBeNull();
    expect(document.activeElement).toBe(trigger);
  });

  it('ignores a disabled item', async () => {
    const { host, trigger, menu, items, stable } = await render();
    trigger.click();
    await stable();
    items()[2].click();
    await stable();
    expect(host.chosen).toEqual([]);
    expect(menu()).not.toBeNull();
  });

  it('closes on Escape (focus to trigger), on Tab and on a click outside', async () => {
    const { root, trigger, menu, items, stable } = await render();
    trigger.click();
    await stable();
    key(items()[1], 'Escape');
    await stable();
    expect(menu()).toBeNull();
    expect(document.activeElement).toBe(trigger);

    trigger.click();
    await stable();
    const tab = key(items()[0], 'Tab');
    await stable();
    expect(tab.defaultPrevented).toBe(false);
    expect(menu()).toBeNull();

    trigger.click();
    await stable();
    root.querySelector<HTMLButtonElement>('.after')!.click();
    await stable();
    expect(menu()).toBeNull();
  });

  it('toggles closed on a second click of the trigger', async () => {
    const { trigger, menu, stable } = await render();
    trigger.click();
    await stable();
    trigger.click();
    await stable();
    expect(menu()).toBeNull();
    expect(trigger.getAttribute('aria-expanded')).toBe('false');
  });
});
