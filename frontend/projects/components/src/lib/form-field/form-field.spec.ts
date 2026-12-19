// Traces to: L2-056 AC2 (labelled controls), the design system's Form field page
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { FormField } from './form-field';
import { TextField } from '../text-field/text-field';
import { SegmentedControl } from '../segmented-control/segmented-control';

@Component({
  imports: [FormField, TextField, SegmentedControl],
  templateUrl: './form-field.spec.host.html',
})
class Host {
  readonly optional = signal(false);
  readonly help = signal('Other computers in Studio see this name.');
  readonly error = signal('');
  readonly warning = signal('');
  readonly name = signal("Ada's MacBook Pro");
  readonly priorities = ['low', 'normal', 'high'];
  readonly priority = signal<string | number | null>('normal');
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const root = fixture.nativeElement as HTMLElement;
  const [field, segmentedField] = Array.from(
    root.querySelectorAll('tutti-form-field'),
  ) as HTMLElement[];
  return { fixture, host: fixture.componentInstance, field, segmentedField };
}

describe('FormField', () => {
  it('is the field block: a label tied to its control by for and id', async () => {
    const { field } = await render();
    expect(field.classList).toContain('field');
    const label = field.querySelector('label.field__label') as HTMLLabelElement;
    const input = field.querySelector('input') as HTMLInputElement;
    expect(label.textContent?.trim()).toBe('Computer name');
    expect(input.id).toBeTruthy();
    expect(label.htmlFor).toBe(input.id);
  });

  it('says "(optional)" when the field is optional', async () => {
    const { fixture, host, field } = await render();
    expect(field.querySelector('.field__optional')).toBeNull();
    host.optional.set(true);
    await fixture.whenStable();
    expect(field.querySelector('.field__label .field__optional')?.textContent).toBe('(optional)');
  });

  it('links its help to the control with aria-describedby', async () => {
    const { field } = await render();
    const help = field.querySelector('.field__help') as HTMLElement;
    const input = field.querySelector('input') as HTMLInputElement;
    expect(help.textContent?.trim()).toBe('Other computers in Studio see this name.');
    expect(input.getAttribute('aria-describedby')).toBe(help.id);
    expect(input.hasAttribute('aria-invalid')).toBe(false);
  });

  it('replaces the help with an error that has an icon, and marks the control invalid', async () => {
    const { fixture, host, field } = await render();
    host.error.set('Enter a name of 1 to 64 characters.');
    await fixture.whenStable();
    const input = field.querySelector('input') as HTMLInputElement;
    const error = field.querySelector('.field__error') as HTMLElement;
    expect(field.querySelector('.field__help')).toBeNull();
    expect(error.textContent?.trim()).toBe('Enter a name of 1 to 64 characters.');
    expect(error.querySelector('tutti-icon')).not.toBeNull();
    expect(input.getAttribute('aria-invalid')).toBe('true');
    expect(input.getAttribute('aria-describedby')).toBe(error.id);
  });

  it('shows a warning as a status under the help', async () => {
    const { fixture, host, field } = await render();
    host.warning.set('No online computer has gpu. The job will wait until one joins.');
    await fixture.whenStable();
    const warning = field.querySelector('.field__warning') as HTMLElement;
    const help = field.querySelector('.field__help') as HTMLElement;
    expect(warning.getAttribute('role')).toBe('status');
    const input = field.querySelector('input') as HTMLInputElement;
    expect(input.getAttribute('aria-describedby')).toBe(`${help.id} ${warning.id}`);
  });

  it('labels a control that is not a native input by aria-labelledby', async () => {
    const { segmentedField } = await render();
    const label = segmentedField.querySelector('.field__label') as HTMLElement;
    const group = segmentedField.querySelector('[role="radiogroup"]') as HTMLElement;
    expect(label.tagName).toBe('LABEL');
    expect(group.getAttribute('aria-labelledby')).toBe(label.id);
  });
});
