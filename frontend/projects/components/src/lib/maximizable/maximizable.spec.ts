// Traces to: L2-292 (AC2, AC3, AC5): what the browser tests cannot time or refuse exactly.
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { OpenDialogs } from '../dialog/open-dialogs';
import { ToastService } from '../toast/toast.service';
import { Maximizable } from './maximizable';

@Component({
  imports: [Maximizable],
  template: `@if (shown()) {
    <section tuttiMaximizable #panel="tuttiMaximizable" aria-label="Graph">
      <button (click)="panel.toggle()">Maximize</button>
    </section>
  }`,
})
class Host {
  readonly shown = signal(true);
}

let answer: { allow: () => void; refuse: () => void };
let exit: ReturnType<typeof vi.fn>;

function setElement(value: Element | null): void {
  Object.defineProperty(document, 'fullscreenElement', { value, configurable: true });
  document.dispatchEvent(new Event('fullscreenchange'));
}

async function render() {
  vi.stubGlobal('matchMedia', () => ({ matches: true, addEventListener() {}, removeEventListener() {} }));
  Object.defineProperty(document, 'fullscreenEnabled', { value: true, configurable: true });
  setElement(null);
  document.documentElement.requestFullscreen = () =>
    new Promise((resolve, reject) => {
      answer = {
        allow: () => (setElement(document.documentElement), resolve()),
        refuse: () => reject(new TypeError('denied')),
      };
    });
  exit = vi.fn(async () => setElement(null));
  (document as unknown as Record<string, unknown>)['exitFullscreen'] = exit;
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const settle = async () => {
    await new Promise((done) => setTimeout(done));
    await fixture.whenStable();
  };
  const el = fixture.nativeElement as HTMLElement;
  const on = () => el.querySelector('section')!.classList.contains('maximizable--on');
  const press = async () => {
    el.querySelector('button')!.click();
    await settle();
  };
  return { fixture, el, on, press, settle };
}

describe('Maximizable', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
    for (const key of ['fullscreenEnabled', 'fullscreenElement', 'exitFullscreen'])
      delete (document as unknown as Record<string, unknown>)[key];
    delete (document.documentElement as unknown as Record<string, unknown>)['requestFullscreen'];
  });

  it('covers the window before the browser answers, and stays when it refuses, without a toast', async () => {
    const { el, on, press, settle } = await render();
    await press();
    expect(on()).toBe(true);
    expect(el.querySelector('section')!.getAttribute('role')).toBe('dialog');
    answer.refuse();
    await settle();
    document.dispatchEvent(new Event('fullscreenerror'));
    expect(on()).toBe(true);
    expect(TestBed.inject(ToastService).toasts()).toEqual([]);
    await press();
    expect(on()).toBe(false);
    expect(el.querySelector('section')!.hasAttribute('role')).toBe(false);
    expect(exit).not.toHaveBeenCalled();
  });

  it('ends full screen that starts after the panel was restored', async () => {
    const { on, press, settle } = await render();
    await press();
    await press();
    answer.allow();
    await settle();
    expect(on()).toBe(false);
    expect(exit).toHaveBeenCalledTimes(1);
    expect(document.fullscreenElement).toBeNull();
  });

  it('ends its full screen and frees the page when it is destroyed', async () => {
    const { fixture, press, settle } = await render();
    await press();
    answer.allow();
    await settle();
    expect(document.documentElement.style.overflow).toBe('hidden');
    fixture.componentInstance.shown.set(false);
    await settle();
    expect(exit).toHaveBeenCalledTimes(1);
    expect(document.documentElement.style.overflow).toBe('');
  });

  it('leaves Escape to an open dialog and to whatever already used it', async () => {
    const { on, press, settle } = await render();
    await press();
    const escape = async (used = false) => {
      const event = new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true });
      if (used) event.preventDefault();
      document.body.dispatchEvent(event);
      await settle();
    };
    const dialogs = TestBed.inject(OpenDialogs);
    dialogs.opened();
    await escape();
    expect(on()).toBe(true);
    dialogs.closed();
    await escape(true);
    expect(on()).toBe(true);
    await escape();
    expect(on()).toBe(false);
  });
});
