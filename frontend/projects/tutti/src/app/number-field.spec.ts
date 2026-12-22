// L2-213, L2-056 — issue 213, public consumer contract.
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Form, FormField, NumberField } from '@tutti/components';

@Component({
  imports: [Form, FormField, NumberField],
  templateUrl: './number-field.spec.host.html',
})
class Host {
  readonly offset = signal<number | null>(12);
  readonly bad = signal(false);
}

describe('NumberField in a Tutti form', () => {
  it('distinguishes signed numbers, zero, incomplete edits and clearing', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const host = fixture.componentInstance;
    const root = fixture.nativeElement as HTMLElement;
    const input = root.querySelector('input')!;
    const description = () => root.querySelector('#' + input.getAttribute('aria-describedby'))?.textContent;
    const edit = async (raw: string) => {
      input.value = raw;
      input.dispatchEvent(new Event('input'));
      await fixture.whenStable();
    };

    expect(input.labels?.[0].textContent?.trim()).toBe('Offset');
    expect(input.type).toBe('number');
    expect(input.value).toBe('12');
    expect(description()).toContain('Seconds');
    await edit('0');
    expect(host.offset()).toBe(0);
    await edit('-2.5');
    expect(host.offset()).toBe(-2.5);
    expect(input.validity.stepMismatch).toBe(false);

    // DOM emulators cannot type a partial sign. Browsers expose it as empty with badInput.
    let incomplete = true;
    Object.defineProperty(input, 'validity', { get: () => ({ badInput: incomplete }) });
    await edit('');
    expect(host.offset()).toBe(-2.5);
    expect(input.getAttribute('aria-invalid')).toBe('true');
    expect(description()).toContain('Enter a number.');
    root.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
    await fixture.whenStable();
    expect(document.activeElement).toBe(input);

    incomplete = false;
    await edit('-3');
    expect(host.offset()).toBe(-3);
    expect(input.hasAttribute('aria-invalid')).toBe(false);
    expect(description()).toContain('Seconds');
    await edit('');
    expect(host.offset()).toBeNull();
    expect(input.value).toBe('');
    host.offset.set(0);
    await fixture.whenStable();
    expect(input.value).toBe('0');
  });
});
