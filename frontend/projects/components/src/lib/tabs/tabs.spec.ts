// Traces to: design system "Tabs" (ARIA tabs, ← / → move between tabs)
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Tabs, type Tab } from './tabs';

@Component({
  imports: [Tabs],
  templateUrl: './tabs.spec.host.html',
})
class Host {
  readonly tabs: Tab[] = [
    { id: 'details', label: 'Details', controls: 'details-panel' },
    { id: 'output', label: 'Output' },
    { id: 'history', label: 'History' },
  ];
  readonly selected = signal('details');
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  document.body.appendChild(fixture.nativeElement);
  await fixture.whenStable();
  const el = fixture.nativeElement as HTMLElement;
  const tabs = Array.from(el.querySelectorAll<HTMLButtonElement>('[role="tab"]'));
  return { fixture, host: fixture.componentInstance, el, tabs };
}

function key(target: HTMLElement, key: string) {
  target.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }));
}

describe('Tabs', () => {
  afterEach(() => document.body.replaceChildren());

  it('names its tabs from idPrefix, so a panel can say which tab labels it', async () => {
    const fixture = TestBed.createComponent(Tabs);
    fixture.componentRef.setInput('tabs', [{ id: 'curl', label: 'curl', controls: 'cli-panel' }, { id: 'node', label: 'Node' }]);
    fixture.componentRef.setInput('label', 'Command-line client');
    fixture.componentRef.setInput('idPrefix', 'cli-tab');
    fixture.componentRef.setInput('selected', 'curl');
    await fixture.whenStable();
    const tabs = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('[role="tab"]'));
    expect(tabs.map((t) => t.id)).toEqual(['cli-tab-curl', 'cli-tab-node']);
    expect(tabs[0].getAttribute('aria-controls')).toBe('cli-panel');
  });

  it('is a labelled tablist of .tab buttons with one selected', async () => {
    const { el, tabs } = await render();
    const list = el.querySelector('[role="tablist"]') as HTMLElement;
    expect(list.classList).toContain('tabs');
    expect(list.getAttribute('aria-label')).toBe('Job');
    expect(tabs.map((t) => t.textContent?.trim())).toEqual(['Details', 'Output', 'History']);
    expect(tabs.every((t) => t.classList.contains('tab') && t.type === 'button')).toBe(true);
    expect(tabs.map((t) => t.getAttribute('aria-selected'))).toEqual(['true', 'false', 'false']);
    expect(tabs[0].getAttribute('aria-controls')).toBe('details-panel');
  });

  it('keeps only the selected tab in the tab order', async () => {
    const { tabs } = await render();
    expect(tabs.map((t) => t.tabIndex)).toEqual([0, -1, -1]);
  });

  it('selects on click, two-way', async () => {
    const { fixture, host, tabs } = await render();
    tabs[1].click();
    await fixture.whenStable();
    expect(host.selected()).toBe('output');
    expect(tabs[1].getAttribute('aria-selected')).toBe('true');
    expect(tabs.map((t) => t.tabIndex)).toEqual([-1, 0, -1]);
  });

  it('moves and selects with the arrow keys, wrapping, and Home / End', async () => {
    const { fixture, host, tabs } = await render();
    tabs[0].focus();
    key(tabs[0], 'ArrowRight');
    await fixture.whenStable();
    expect(host.selected()).toBe('output');
    expect(document.activeElement).toBe(tabs[1]);

    key(tabs[1], 'ArrowLeft');
    key(tabs[0], 'ArrowLeft');
    await fixture.whenStable();
    expect(host.selected()).toBe('history');
    expect(document.activeElement).toBe(tabs[2]);

    key(tabs[2], 'Home');
    await fixture.whenStable();
    expect(document.activeElement).toBe(tabs[0]);
    key(tabs[0], 'End');
    await fixture.whenStable();
    expect(document.activeElement).toBe(tabs[2]);
    expect(host.selected()).toBe('history');
  });
});
