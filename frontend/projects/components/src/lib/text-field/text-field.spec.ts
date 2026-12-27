// Traces to: L2-056 AC2 (labelled, keyboard-reachable controls), the design system's Text field page
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { FormField as SignalFormField, form, required } from '@angular/forms/signals';
import { TextField, TextFieldSize } from './text-field';

@Component({
  imports: [TextField, SignalFormField],
  templateUrl: './text-field.spec.host.html',
})
class Host {
  readonly value = signal('');
  readonly mono = signal(false);
  readonly size = signal<TextFieldSize>('md');
  readonly disabled = signal(false);
  readonly invalid = signal(false);
  touches = 0;
  readonly model = signal({ name: 'Studio' });
  readonly profile = form(this.model, (p) => required(p.name));
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const [input, search, bound] = Array.from(
    fixture.nativeElement.querySelectorAll('input'),
  ) as HTMLInputElement[];
  return { fixture, host: fixture.componentInstance, input, search, bound };
}

function type(input: HTMLInputElement, text: string) {
  input.value = text;
  input.dispatchEvent(new Event('input'));
}

describe('TextField', () => {
  it('is a native text input with the input block, mono and size modifiers', async () => {
    const { fixture, host, input } = await render();
    expect(input.type).toBe('text');
    expect(input.classList).toContain('input');
    expect(input.classList).not.toContain('input--mono');
    expect(input.placeholder).toBe('github.com/acme/web');

    host.mono.set(true);
    host.size.set('sm');
    await fixture.whenStable();
    expect(input.classList).toContain('input--mono');
    expect(input.classList).toContain('input--sm');
  });

  // L2-304: the pairing code on a tablet.
  it('for a code asks for the number keys and one-time codes', async () => {
    const fixture = TestBed.createComponent(TextField);
    fixture.componentRef.setInput('code', true);
    await fixture.whenStable();
    const input = fixture.nativeElement.querySelector('input') as HTMLInputElement;
    expect(input.classList).toContain('input--code');
    expect([input.inputMode, input.autocomplete]).toEqual(['numeric', 'one-time-code']);
  });

  it('binds its value both ways', async () => {
    const { fixture, host, input } = await render();
    type(input, 'main');
    expect(host.value()).toBe('main');
    host.value.set('release/1.2');
    await fixture.whenStable();
    expect(input.value).toBe('release/1.2');
  });

  it('empties the input when its own value is set back to empty before the page renders the typing', async () => {
    const { fixture, input } = await render();
    const field = fixture.debugElement.query((d) => d.componentInstance instanceof TextField).componentInstance as TextField;
    field.value.set('');
    await fixture.whenStable();
    type(input, 'https://dash.home.local'); // no render in between, as when Enter comes fast
    field.value.set('');
    await fixture.whenStable();
    expect(input.value).toBe('');
  });

  it('reports touch on blur, and shows disabled and invalid', async () => {
    const { fixture, host, input } = await render();
    input.dispatchEvent(new Event('blur'));
    expect(host.touches).toBe(1);

    host.disabled.set(true);
    host.invalid.set(true);
    await fixture.whenStable();
    expect(input.disabled).toBe(true);
    expect(input.getAttribute('aria-invalid')).toBe('true');
  });

  it('draws the search variant with a magnifier inside and its own name', async () => {
    const { fixture, search } = await render();
    const block = fixture.nativeElement.querySelectorAll('tutti-text-field')[1] as HTMLElement;
    expect(block.classList).toContain('search');
    expect(search.type).toBe('search');
    expect(search.classList).toContain('input--sm');
    expect(search.getAttribute('aria-label')).toBe('Search jobs');
    expect(block.querySelector('tutti-icon')).not.toBeNull();
  });

  it('works with Angular signal forms', async () => {
    const { fixture, host, bound } = await render();
    expect(bound.value).toBe('Studio');
    type(bound, '');
    await fixture.whenStable();
    expect(host.model().name).toBe('');
    expect(bound.getAttribute('aria-invalid')).toBe('true');
  });
});
