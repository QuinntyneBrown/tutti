// Traces to: L2-055 AC2 (dialogs fill the screen on phones), L2-056 (keyboard: focus trapped,
// Escape closes, focus returns to the opener), design system dialog page (role, aria-modal, sizes).
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Dialog, DialogFooter, DialogHeaderAction, DialogSize } from './dialog';
import { DialogText } from '../dialog-text/dialog-text';

@Component({
  imports: [Dialog, DialogFooter, DialogHeaderAction, DialogText],
  templateUrl: './dialog.spec.host.html',
})
class Host {
  readonly open = signal(false);
  readonly description = signal<string | undefined>(undefined);
  readonly size = signal<DialogSize>('md');
  readonly busy = signal(false);
  readonly withField = signal(false);
  readonly withHeaderAction = signal(false);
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

describe('Dialog', () => {
  it('renders nothing while closed', async () => {
    const { panel } = await render();
    expect(panel()).toBeNull();
  });

  it('opens a modal dialog labelled by its title over the scrim', async () => {
    const { root, host, fixture, openIt, panel } = await render();
    host.description.set('The agent stops and the job moves to Cancelled.');
    await openIt();
    const dialog = panel()!;
    expect(root.querySelector('.dialog')).not.toBeNull();
    expect(dialog.classList).toContain('dialog__panel');
    expect(dialog.getAttribute('aria-modal')).toBe('true');
    const title = root.querySelector(`#${dialog.getAttribute('aria-labelledby')}`)!;
    expect(title.classList).toContain('dialog__title');
    expect(title.textContent).toContain('Cancel “Fix flaky test”?');
    const description = root.querySelector(`#${dialog.getAttribute('aria-describedby')}`)!;
    expect(description.classList).toContain('dialog__description');
    expect(root.querySelector('.dialog__body')!.textContent).toContain("Kofi's ThinkPad");
    expect(root.querySelector('.dialog__footer .danger')).not.toBeNull();

    host.description.set(undefined);
    await fixture.whenStable();
    expect(dialog.hasAttribute('aria-describedby')).toBe(false);
  });

  it('sets the size modifier on the panel, and the lg modifier on the scrim', async () => {
    const { root, host, fixture, openIt, panel } = await render();
    host.size.set('sm');
    await openIt();
    expect(panel()!.classList).toContain('dialog__panel--sm');
    host.size.set('lg');
    await fixture.whenStable();
    expect(panel()!.classList).toContain('dialog__panel--lg');
    expect(root.querySelector('.dialog')!.classList).toContain('dialog--lg');
  });

  it('focuses the safe button on a confirmation, and the first field when there is one', async () => {
    const first = await render();
    await first.openIt();
    expect(document.activeElement).toBe(first.root.querySelector('.safe'));
    first.fixture.destroy();

    const second = await render();
    second.host.withField.set(true);
    await second.fixture.whenStable();
    await second.openIt();
    expect(document.activeElement).toBe(second.root.querySelector('.field'));
  });

  it('traps Tab and Shift+Tab inside the panel', async () => {
    const { root, openIt } = await render();
    await openIt();
    const close = root.querySelector<HTMLButtonElement>('.dialog__close')!;
    const danger = root.querySelector<HTMLButtonElement>('.danger')!;
    danger.focus();
    expect(key(danger, 'Tab').defaultPrevented).toBe(true);
    expect(document.activeElement).toBe(close);
    expect(key(close, 'Tab', true).defaultPrevented).toBe(true);
    expect(document.activeElement).toBe(danger);
  });

  it('closes on Escape, emits closed and returns focus to the opener', async () => {
    const { root, host, fixture, openIt, panel } = await render();
    await openIt();
    key(document.activeElement!, 'Escape');
    await fixture.whenStable();
    expect(panel()).toBeNull();
    expect(host.open()).toBe(false);
    expect(host.closed).toBe(1);
    expect(document.activeElement).toBe(root.querySelector('.opener'));
  });

  it('closes from the × button, labelled Close', async () => {
    const { root, host, fixture, openIt } = await render();
    await openIt();
    const close = root.querySelector<HTMLButtonElement>('.dialog__close')!;
    expect(close.getAttribute('aria-label')).toBe('Close');
    close.click();
    await fixture.whenStable();
    expect(host.open()).toBe(false);
  });

  it('does not close while busy', async () => {
    const { root, host, fixture, openIt, panel } = await render();
    await openIt();
    host.busy.set(true);
    await fixture.whenStable();
    key(document.activeElement!, 'Escape');
    await fixture.whenStable();
    expect(panel()).not.toBeNull();
    expect(root.querySelector<HTMLButtonElement>('.dialog__close')!.disabled).toBe(true);
    expect(host.closed).toBe(0);
  });

  it('projects optional header actions before the close button', async () => {
    const { root, host, fixture, openIt } = await render();
    host.withHeaderAction.set(true);
    await fixture.whenStable();
    await openIt();
    const actions = root.querySelector('.dialog__header-actions');
    const headerAction = actions?.querySelector('.header-action');
    const close = root.querySelector('.dialog__close');
    expect(actions).not.toBeNull();
    expect(headerAction?.textContent).toContain('Open full editor');
    expect(Boolean(actions!.compareDocumentPosition(close!) & Node.DOCUMENT_POSITION_FOLLOWING)).toBe(true);
  });
});
