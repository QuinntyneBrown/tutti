import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import {
  FlexibleLayoutConfig,
  FlexibleLayoutView,
  LinkOptionsConfig,
  LinkOptionsInspectorView,
  Tab,
  Tabs,
  WebPageView,
} from '@tutti/components';

@Component({
  standalone: true,
  imports: [Tabs, FlexibleLayoutView, WebPageView, LinkOptionsInspectorView],
  templateUrl: './flexible-layouts.spec.host.html',
})
class FlexibleLayoutsHost {
  readonly tabs: readonly Tab[] = [
    { id: 'overview', label: 'Overview' },
    { id: 'links', label: 'Links' },
  ];
  readonly selectedTab = signal('overview');

  readonly layoutConfig = signal<FlexibleLayoutConfig>({
    direction: 'columns',
    containers: [
      {
        id: 'c1',
        sizePercent: 50,
        frames: [{ id: 'f1', title: 'Primary View', content: 'Live metrics', accent: 'signal' }],
      },
      {
        id: 'c2',
        sizePercent: 50,
        frames: [{ id: 'f2', title: 'Secondary View', content: 'Logs', accent: 'none' }],
      },
    ],
  });
  readonly selectedFrameId = signal<string | null>('f1');

  readonly embedUrl = signal('https://docs.tutti.local/runbook');
  readonly embedFailed = signal(false);

  readonly linkConfig = signal<LinkOptionsConfig>({
    label: 'Open runbook',
    url: 'https://docs.tutti.local/runbook',
    displayFormat: 'link',
    openInNewTab: true,
  });
}

describe('Flexible panes, tabs and safe linked views (L2-229)', () => {
  it('supports frame selection, splitter resizing, container removal, sandboxed embeds, URL policy rejection and link options', () => {
    TestBed.configureTestingModule({ imports: [FlexibleLayoutsHost] });
    const fixture = TestBed.createComponent(FlexibleLayoutsHost);
    fixture.detectChanges();
    const host = fixture.componentInstance;
    const el: HTMLElement = fixture.nativeElement;

    // Select second frame
    el.querySelector<HTMLElement>('[data-frame-select="f2"]')!.click();
    fixture.detectChanges();
    expect(host.selectedFrameId()).toBe('f2');

    // Resize container 1 via keyboard on splitter
    const splitter = el.querySelector<HTMLElement>('[data-flex-splitter="0"]')!;
    splitter.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true }));
    fixture.detectChanges();
    expect(host.layoutConfig().containers[0].sizePercent).toBe(55);
    expect(host.layoutConfig().containers[1].sizePercent).toBe(45);

    // Valid URL renders sandboxed iframe with no-referrer
    const iframe = el.querySelector<HTMLIFrameElement>('tutti-web-page-view iframe');
    expect(iframe).not.toBeNull();
    expect(iframe!.getAttribute('sandbox')).toBe('allow-same-origin');
    expect(iframe!.getAttribute('referrerpolicy')).toBe('no-referrer');

    // Unsafe javascript: URL is blocked — no iframe rendered
    host.embedUrl.set('javascript:alert(1)');
    fixture.detectChanges();
    expect(el.querySelector('tutti-web-page-view iframe')).toBeNull();
    expect(el.querySelector('tutti-web-page-view')?.textContent).toContain('Blocked');

    // Blank URL is rejected cleanly
    host.embedUrl.set('   ');
    fixture.detectChanges();
    expect(el.querySelector('tutti-web-page-view iframe')).toBeNull();

    // Load failure displays error with retry without breaking surrounding panes
    host.embedUrl.set('https://docs.tutti.local/runbook');
    host.embedFailed.set(true);
    fixture.detectChanges();
    expect(el.querySelector('tutti-web-page-view')?.textContent).toContain('could not load');
    el.querySelector<HTMLButtonElement>('tutti-web-page-view [data-retry-embed]')!.click();
    fixture.detectChanges();
    expect(host.embedFailed()).toBe(false);

    // Remove second container and verify persisted config updates
    el.querySelector<HTMLButtonElement>('[data-remove-container="c2"]')!.click();
    fixture.detectChanges();
    expect(host.layoutConfig().containers.length).toBe(1);

    // Link inspector rejects unsafe URL and preserves last valid URL in host config
    const urlInput = el.querySelector<HTMLInputElement>('[data-link-url]')!;
    urlInput.value = 'data:text/html,<script>alert(1)</script>';
    urlInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    expect(el.querySelector('tutti-link-options-inspector-view')?.textContent).toContain('http:// or https://');
    expect(host.linkConfig().url).toBe('https://docs.tutti.local/runbook');

    // Valid URL + format switch to button emits updated config and renders unchanged tutti-button preview
    urlInput.value = 'https://docs.tutti.local/runbook';
    urlInput.dispatchEvent(new Event('input'));
    const formatSelect = el.querySelector<HTMLSelectElement>('[data-link-format]')!;
    formatSelect.value = 'button';
    formatSelect.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    expect(host.linkConfig().displayFormat).toBe('button');
    expect(el.querySelector('tutti-link-options-inspector-view [tutti-button]')).not.toBeNull();
  });
});
