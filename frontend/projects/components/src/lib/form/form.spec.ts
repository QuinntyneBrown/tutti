// Traces to: L2-037 (new job form: invalid fields, submit), L2-056 AC2, the design system's Form layout page
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Button } from '../button/button';
import { FormActions } from '../form-actions/form-actions';
import { FormField } from '../form-field/form-field';
import { FormRow } from '../form-row/form-row';
import { TextField } from '../text-field/text-field';
import { Form } from './form';

@Component({
  imports: [Form, FormRow, FormActions, FormField, TextField, Button],
  templateUrl: './form.spec.host.html',
})
class Host {
  readonly title = signal('');
  readonly titleError = signal('');
  readonly refError = signal('');
  readonly compact = signal(false);
  submits = 0;

  submit(): void {
    this.submits++;
    this.refError.set('Enter a branch or tag.');
  }
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;
  return { fixture, host: fixture.componentInstance, form };
}

describe('Form layout', () => {
  it('is a novalidate form with the form block, a form row and form actions', async () => {
    const { form } = await render();
    expect(form.classList).toContain('form');
    expect(form.noValidate).toBe(true);
    const row = form.querySelector('tutti-form-row') as HTMLElement;
    expect(row.classList).toContain('form-row');
    expect(row.classList).toContain('form-row--fill-12');
    expect(form.querySelector('tutti-form-actions')?.classList).toContain('form-actions');
  });

  // MP Create and Join dialogs stack their fields 16px apart (gap-4); New job keeps 20px.
  it('marks a compact form with the form--compact modifier', async () => {
    const { fixture, form } = await render();
    expect(form.classList).not.toContain('form--compact');
    fixture.componentInstance.compact.set(true);
    await fixture.whenStable();
    expect(form.classList).toContain('form--compact');
  });

  it('on submit, stays on the page and moves focus to the first invalid field', async () => {
    const { fixture, host, form } = await render();
    const submit = form.querySelector('button[type="submit"]') as HTMLButtonElement;
    const event = new Event('submit', { cancelable: true });
    form.dispatchEvent(event);
    await fixture.whenStable();
    expect(event.defaultPrevented).toBe(true);
    expect(host.submits).toBe(1);
    const inputs = form.querySelectorAll('input');
    expect(document.activeElement).toBe(inputs[2]);
    expect(submit).toBeTruthy();
  });
});
