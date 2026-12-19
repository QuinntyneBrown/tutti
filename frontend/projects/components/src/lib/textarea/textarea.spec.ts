// Traces to: L2-037 (job prompt with its counter), L2-056 AC2, the design system's Textarea page
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { FormField } from '../form-field/form-field';
import { Textarea } from './textarea';

@Component({
  imports: [FormField, Textarea],
  templateUrl: './textarea.spec.host.html',
})
class Host {
  readonly prompt = signal('Add an "Export CSV" button.');
  readonly mono = signal(false);
  readonly disabled = signal(false);
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const root = fixture.nativeElement as HTMLElement;
  const textarea = root.querySelector('textarea') as HTMLTextAreaElement;
  return { fixture, host: fixture.componentInstance, root, textarea };
}

describe('Textarea', () => {
  it('is a native textarea of 4 rows with the textarea block, labelled by its field', async () => {
    const { root, textarea } = await render();
    expect(textarea.classList).toContain('textarea');
    expect(textarea.rows).toBe(4);
    expect(textarea.maxLength).toBe(65536);
    expect((root.querySelector('label') as HTMLLabelElement).htmlFor).toBe(textarea.id);
  });

  it('binds its value both ways', async () => {
    const { fixture, host, textarea } = await render();
    expect(textarea.value).toBe('Add an "Export CSV" button.');
    textarea.value = 'Fix the flaky test';
    textarea.dispatchEvent(new Event('input'));
    expect(host.prompt()).toBe('Fix the flaky test');
    host.prompt.set('');
    await fixture.whenStable();
    expect(textarea.value).toBe('');
  });

  it('counts used / limit with a thousands separator, described with the help', async () => {
    const { fixture, host, root, textarea } = await render();
    const counter = root.querySelector('.field__counter') as HTMLElement;
    expect(counter.textContent?.trim()).toBe('27 / 65,536');
    host.prompt.set('x'.repeat(1500));
    await fixture.whenStable();
    expect(counter.textContent?.trim()).toBe('1,500 / 65,536');
    const help = root.querySelector('.field__help') as HTMLElement;
    expect(textarea.getAttribute('aria-describedby')).toBe(`${help.id} ${counter.id}`);
  });

  it('has a mono variant and honours disabled', async () => {
    const { fixture, host, textarea } = await render();
    host.mono.set(true);
    host.disabled.set(true);
    await fixture.whenStable();
    expect(textarea.classList).toContain('textarea--mono');
    expect(textarea.disabled).toBe(true);
  });
});
