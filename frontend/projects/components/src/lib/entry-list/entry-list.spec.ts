// Traces to: design system "Entry list" (MP ClientDrawer Allowed web origins), L2-078 (the drawer's origins)
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { EntryList } from './entry-list';

@Component({
  imports: [EntryList],
  templateUrl: './entry-list.spec.host.html',
})
class Host {
  readonly entries = signal(['https://kitchen.local:5173', 'http://192.168.1.40:3000']);
  readonly error = signal('');
  readonly disabled = signal(false);
  readonly draft = signal('');
  readonly added: string[] = [];
  removeEntry(entry: string) {
    this.entries.update((list) => list.filter((e) => e !== entry));
  }
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  document.body.appendChild(fixture.nativeElement);
  await fixture.whenStable();
  const el = fixture.nativeElement as HTMLElement;
  return { fixture, host: fixture.componentInstance, el, input: el.querySelector('input')! };
}

const removeButtons = (el: HTMLElement) => Array.from(el.querySelectorAll<HTMLButtonElement>('.entry-list__remove'));

describe('EntryList', () => {
  afterEach(() => document.body.replaceChildren());

  it('lists each value in mono with a remove button named after it', async () => {
    const { el } = await render();
    const list = el.querySelector('ul.entry-list')!;
    expect(list.getAttribute('aria-label')).toBe('Allowed origins');
    expect(Array.from(list.querySelectorAll('.entry-list__value')).map((v) => v.textContent?.trim())).toEqual([
      'https://kitchen.local:5173',
      'http://192.168.1.40:3000',
    ]);
    expect(removeButtons(el).map((b) => b.getAttribute('aria-label'))).toEqual(['Remove https://kitchen.local:5173', 'Remove http://192.168.1.40:3000']);
  });

  it('has no list when empty, only the labelled field with its help and Add', async () => {
    const { fixture, host, el, input } = await render();
    host.entries.set([]);
    await fixture.whenStable();
    expect(el.querySelector('ul')).toBeNull();
    const label = el.querySelector('label')!;
    expect(label.textContent?.trim()).toBe('Add origin');
    expect(label.getAttribute('for')).toBe(input.id);
    expect(input.getAttribute('placeholder')).toBe('https://');
    expect(el.querySelector('.field__help')?.textContent?.trim()).toContain('Scheme and host');
    expect(Array.from(el.querySelectorAll('button')).find((b) => b.textContent?.trim() === 'Add')).toBeTruthy();
  });

  it('asks to add the draft with Add or Enter, and leaves the decision to its parent', async () => {
    const { fixture, host, el, input } = await render();
    input.value = ' https://dash.home.local ';
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    const add = Array.from(el.querySelectorAll('button')).find((b) => b.textContent?.trim() === 'Add')!;
    add.click();
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }));
    expect(host.added).toEqual(['https://dash.home.local', 'https://dash.home.local']);
  });

  it('empties the field when its parent clears it after an add', async () => {
    const { fixture, el, input } = await render();
    input.value = 'https://dash.home.local';
    input.dispatchEvent(new Event('input')); // no render before the clear, as when Enter comes fast
    fixture.debugElement.children[0].componentInstance.clear();
    await fixture.whenStable();
    expect(el.querySelector('input')!.value).toBe('');
    expect(fixture.componentInstance.draft()).toBe('');
  });

  it('shows an error on the field and marks it invalid', async () => {
    const { fixture, host, el, input } = await render();
    host.error.set('Enter an origin like https://kitchen.local:5173 — scheme and host, no path.');
    await fixture.whenStable();
    expect(el.querySelector('.field__error')?.textContent).toContain('scheme and host, no path.');
    expect(input.getAttribute('aria-invalid')).toBe('true');
  });

  it('removes a value, moves focus to the next remove button, then to the field, and says so', async () => {
    const { fixture, el, input } = await render();
    removeButtons(el)[0].focus();
    removeButtons(el)[0].click();
    await fixture.whenStable();
    expect(removeButtons(el).length).toBe(1);
    expect(document.activeElement).toBe(removeButtons(el)[0]);
    expect(el.querySelector('[aria-live="polite"]')?.textContent?.trim()).toBe('Removed https://kitchen.local:5173');
    removeButtons(el)[0].click();
    await fixture.whenStable();
    expect(document.activeElement).toBe(input);
  });

  it('is disabled while its form saves', async () => {
    const { fixture, host, el, input } = await render();
    host.disabled.set(true);
    await fixture.whenStable();
    expect(removeButtons(el).every((b) => b.disabled)).toBe(true);
    expect(input.disabled).toBe(true);
    expect(Array.from(el.querySelectorAll('button')).find((b) => b.textContent?.trim() === 'Add')!.disabled).toBe(true);
  });
});
