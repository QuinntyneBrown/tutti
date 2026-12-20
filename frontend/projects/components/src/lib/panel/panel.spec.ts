// Traces to: L2-055 (panels scroll inside from 992 px), L2-056 (each region is a labelled section; AC1/AC2 keyboard-scrollable)
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Panel } from './panel';

@Component({
  imports: [Panel],
  templateUrl: './panel.spec.host.html',
})
class Host {
  readonly meta = signal<string | null>('4 of 5 online · 3 running');
  readonly metaMono = signal(false);
  readonly centered = signal(false);
  readonly ruled = signal(false);
  readonly keyboardScroll = signal(false);
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const panel = fixture.nativeElement.querySelector('section') as HTMLElement;
  return { fixture, host: fixture.componentInstance, panel };
}

describe('Panel', () => {
  it('is a section labelled by its h2 title', async () => {
    const { panel } = await render();
    expect(panel.classList).toContain('panel');
    const title = panel.querySelector('h2.panel__title') as HTMLElement;
    expect(title.textContent?.trim()).toBe('Computers');
    expect(title.id).toBe('network-title');
    expect(panel.getAttribute('aria-labelledby')).toBe('network-title');
    expect(title.getAttribute('tabindex')).toBe('-1');
  });

  // L2-056 AC1, AC2 (axe scrollable-region-focusable): a scroll area with nothing focusable in it takes focus itself.
  it('makes the scroll area a focusable region named by the title when asked', async () => {
    const { fixture, host, panel } = await render();
    const scroll = panel.querySelector('.panel__scroll') as HTMLElement;
    expect(scroll.hasAttribute('tabindex')).toBe(false);
    expect(scroll.hasAttribute('role')).toBe(false);
    host.keyboardScroll.set(true);
    await fixture.whenStable();
    expect(scroll.getAttribute('tabindex')).toBe('0');
    expect(scroll.getAttribute('role')).toBe('region');
    expect(scroll.getAttribute('aria-labelledby')).toBe('network-title');
  });

  it('generates a title id when none is given', async () => {
    const fixture = TestBed.createComponent(Panel);
    fixture.componentRef.setInput('heading', 'Jobs');
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    const id = el.querySelector('h2')!.id;
    expect(id).toMatch(/^tutti-panel-\d+$/);
    expect(el.getAttribute('aria-labelledby')).toBe(id);
  });

  it('shows the meta, plain or mono, and hides it when absent', async () => {
    const { fixture, host, panel } = await render();
    const meta = () => panel.querySelector('.panel__meta');
    expect(meta()?.textContent?.trim()).toBe('4 of 5 online · 3 running');
    expect(meta()?.classList).not.toContain('panel__meta--mono');
    host.metaMono.set(true);
    await fixture.whenStable();
    expect(meta()?.classList).toContain('panel__meta--mono');
    host.meta.set(null);
    await fixture.whenStable();
    expect(meta()).toBeNull();
  });

  it('projects head extras into the head, the lead above the scroll area and the body into it', async () => {
    const { fixture, host, panel } = await render();
    expect(panel.querySelector('.panel__head #tabs')).not.toBeNull();
    expect(panel.querySelector('.panel__head')!.nextElementSibling!.id).toBe('filters');
    const scroll = panel.querySelector('.panel__scroll') as HTMLElement;
    expect(scroll.querySelector('#list')).not.toBeNull();
    expect(scroll.querySelector('#filters')).toBeNull();

    expect(panel.querySelector('.panel__head')!.classList).not.toContain('panel__head--center');
    expect(scroll.classList).not.toContain('panel__scroll--ruled');
    host.centered.set(true);
    host.ruled.set(true);
    await fixture.whenStable();
    expect(panel.querySelector('.panel__head')!.classList).toContain('panel__head--center');
    expect(scroll.classList).toContain('panel__scroll--ruled');
  });
});
