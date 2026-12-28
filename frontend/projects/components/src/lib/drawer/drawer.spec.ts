// Traces to: L2-038 (job detail drawer: opens over the page, closes back to it), L2-056 (keyboard),
// design system drawer page (role dialog, focus to Close on open, trapped and returned, wide variant).
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Drawer, DrawerEyebrow, DrawerFooter } from './drawer';
import { DrawerSection } from '../drawer-section/drawer-section';
import { Dialog } from '../dialog/dialog';

@Component({
  imports: [Drawer, DrawerEyebrow, DrawerFooter, DrawerSection, Dialog],
  templateUrl: './drawer.spec.host.html',
})
class Host {
  readonly open = signal(false);
  readonly eyebrow = signal<string | undefined>('Running on Kofi\'s ThinkPad');
  readonly wide = signal(false);
  readonly padded = signal(true);
  readonly confirm = signal(false);
  closed = 0;
}

function key(target: Element, k: string, shiftKey = false) {
  const event = new KeyboardEvent('keydown', { key: k, shiftKey, bubbles: true, cancelable: true });
  target.dispatchEvent(event);
  return event;
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const root = fixture.nativeElement as HTMLElement;
  const host = fixture.componentInstance;
  const openIt = async () => {
    const opener = root.querySelector<HTMLButtonElement>('.opener')!;
    opener.focus();
    opener.click();
    await fixture.whenStable();
  };
  return { fixture, root, host, openIt, panel: () => root.querySelector<HTMLElement>('[role="dialog"]') };
}

describe('Drawer', () => {
  // MP: a dialog opened from a drawer (Leave, consent, Cancel job) dims the page once. The drawer
  // yields its scrim while a dialog is open, and takes it back when the dialog closes.
  it('drops its own scrim while a dialog is open over it', async () => {
    const { fixture, root, host, openIt } = await render();
    await openIt();
    const scrim = root.querySelector<HTMLElement>('.drawer')!;
    expect(scrim.classList).not.toContain('drawer--under-dialog');
    host.confirm.set(true);
    await fixture.whenStable();
    expect(root.querySelector('.dialog')).not.toBeNull();
    expect(scrim.classList).toContain('drawer--under-dialog');
    host.confirm.set(false);
    await fixture.whenStable();
    expect(scrim.classList).not.toContain('drawer--under-dialog');
  });

  it('renders nothing while closed', async () => {
    const { panel } = await render();
    expect(panel()).toBeNull();
  });

  it('opens a modal side panel labelled by its title, with eyebrow, body and footer', async () => {
    const { root, openIt, panel } = await render();
    await openIt();
    const drawer = panel()!;
    expect(drawer.tagName).toBe('ASIDE');
    expect(drawer.classList).toContain('drawer__panel');
    expect(drawer.getAttribute('aria-modal')).toBe('true');
    const title = root.querySelector(`#${drawer.getAttribute('aria-labelledby')}`)!;
    expect(title.classList).toContain('drawer__title');
    expect(title.textContent).toContain('Fix flaky test');
    expect(root.querySelector('.drawer__eyebrow .computer')).not.toBeNull();
    expect(root.querySelector('.drawer__eyebrow-text')!.textContent).toContain("Kofi's ThinkPad");
    expect(root.querySelector('.drawer__body .drawer__content .drawer__section')).not.toBeNull();
    expect(root.querySelector('.drawer__footer .retry')).not.toBeNull();
  });

  it('has a wide variant and an unpadded body', async () => {
    const { root, host, fixture, openIt, panel } = await render();
    host.wide.set(true);
    host.padded.set(false);
    await openIt();
    expect(panel()!.classList).toContain('drawer__panel--wide');
    expect(root.querySelector('.drawer__content')).toBeNull();
    expect(root.querySelector(".drawer__body .drawer__section")).not.toBeNull();
    host.wide.set(false);
    await fixture.whenStable();
    expect(panel()!.classList).not.toContain('drawer__panel--wide');
  });

  it('moves focus to Close on open and traps Tab', async () => {
    const { root, openIt } = await render();
    await openIt();
    const close = root.querySelector<HTMLButtonElement>('.drawer__close')!;
    expect(close.getAttribute('aria-label')).toBe('Close');
    expect(document.activeElement).toBe(close);
    const retry = root.querySelector<HTMLButtonElement>('.retry')!;
    retry.focus();
    expect(key(retry, 'Tab').defaultPrevented).toBe(true);
    expect(document.activeElement).toBe(close);
    key(close, 'Tab', true);
    expect(document.activeElement).toBe(retry);
  });

  it('closes on Escape and returns focus to the opener', async () => {
    const { root, host, fixture, openIt, panel } = await render();
    await openIt();
    key(document.activeElement!, 'Escape');
    await fixture.whenStable();
    expect(panel()).toBeNull();
    expect(host.open()).toBe(false);
    expect(host.closed).toBe(1);
    expect(document.activeElement).toBe(root.querySelector('.opener'));
  });

  it('closes on a click on the scrim, not on the panel', async () => {
    const { root, host, fixture, openIt } = await render();
    await openIt();
    root.querySelector<HTMLElement>('.drawer__panel')!.click();
    await fixture.whenStable();
    expect(host.open()).toBe(true);
    root.querySelector<HTMLElement>('.drawer')!.click();
    await fixture.whenStable();
    expect(host.open()).toBe(false);
  });
});
