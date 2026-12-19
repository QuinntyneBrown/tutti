// Traces to: L2-036 (jobs filter: All · Blocked · Queued · Running · Done with counts),
// L2-055 AC1 (one line on phones), L2-056 AC2 (keyboard)
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { StatusTabs, type StatusTab } from './status-tabs';

@Component({
  imports: [StatusTabs],
  templateUrl: './status-tabs.spec.host.html',
})
class Host {
  readonly tabs = signal<StatusTab[]>([
    { id: 'all', label: 'All' },
    { id: 'blocked', label: 'Blocked', count: 2 },
    { id: 'queued', label: 'Queued', count: 4 },
    { id: 'running', label: 'Running', count: 3 },
    { id: 'done', label: 'Done', count: 5 },
  ]);
  readonly selected = signal('all');
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  document.body.appendChild(fixture.nativeElement);
  await fixture.whenStable();
  const el = fixture.nativeElement as HTMLElement;
  const tabs = () => Array.from(el.querySelectorAll<HTMLButtonElement>('[role="tab"]'));
  return { fixture, host: fixture.componentInstance, el, tabs };
}

function key(target: HTMLElement, key: string) {
  target.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }));
}

describe('StatusTabs', () => {
  afterEach(() => document.body.replaceChildren());

  it('is a tablist labelled "Filter by status"', async () => {
    const { el, tabs } = await render();
    const list = el.querySelector('[role="tablist"]') as HTMLElement;
    expect(list.classList).toContain('status-tabs');
    expect(list.getAttribute('aria-label')).toBe('Filter by status');
    expect(tabs().every((t) => t.classList.contains('status-tabs__tab'))).toBe(true);
    expect(tabs().map((t) => t.getAttribute('aria-selected'))).toEqual([
      'true',
      'false',
      'false',
      'false',
      'false',
    ]);
  });

  it('shows each count in mono and makes it part of the tab name', async () => {
    const { tabs } = await render();
    expect(tabs()[0].querySelector('.status-tabs__count')).toBeNull();
    expect(tabs()[2].querySelector('.status-tabs__count')?.textContent?.trim()).toBe('4');
    expect(tabs()[2].getAttribute('aria-label')).toBe('Queued 4');
    expect(tabs()[0].getAttribute('aria-label')).toBe('All');
  });

  it('hides counts while they are unknown (loading)', async () => {
    const { fixture, host, el } = await render();
    host.tabs.update((tabs) => tabs.map((t) => ({ ...t, count: null })));
    await fixture.whenStable();
    expect(el.querySelector('.status-tabs__count')).toBeNull();
  });

  it('uses a roving tab stop: only the selected tab is tabbable', async () => {
    const { tabs } = await render();
    expect(tabs().map((t) => t.tabIndex)).toEqual([0, -1, -1, -1, -1]);
  });

  it('selects on click and with the arrow keys, two-way', async () => {
    const { fixture, host, tabs } = await render();
    tabs()[3].click();
    await fixture.whenStable();
    expect(host.selected()).toBe('running');
    expect(tabs().map((t) => t.tabIndex)).toEqual([-1, -1, -1, 0, -1]);

    tabs()[3].focus();
    key(tabs()[3], 'ArrowRight');
    await fixture.whenStable();
    expect(host.selected()).toBe('done');
    expect(document.activeElement).toBe(tabs()[4]);

    key(tabs()[4], 'ArrowRight');
    await fixture.whenStable();
    expect(host.selected()).toBe('all');
    expect(document.activeElement).toBe(tabs()[0]);

    key(tabs()[0], 'ArrowLeft');
    await fixture.whenStable();
    expect(host.selected()).toBe('done');
  });

  it('follows the selection set from outside', async () => {
    const { fixture, host, tabs } = await render();
    host.selected.set('blocked');
    await fixture.whenStable();
    expect(tabs()[1].getAttribute('aria-selected')).toBe('true');
    expect(tabs()[1].tabIndex).toBe(0);
  });
});
