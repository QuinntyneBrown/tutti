// Traces to: L2-056 AC2, the design system's Radio group page
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { RadioGroup, RadioOption, RadioOrientation } from './radio-group';

@Component({
  imports: [RadioGroup],
  templateUrl: './radio-group.spec.host.html',
})
class Host {
  readonly options: readonly RadioOption[] = [
    {
      value: 'any',
      label: 'Any computer',
      description: 'The first one with a free slot claims it.',
    },
    { value: 'self', label: 'Only this computer' },
    { value: 'capability', label: 'Computers with a capability', disabled: true },
  ];
  readonly runOn = signal<string | null>('any');
  readonly orientation = signal<RadioOrientation>('vertical');
  readonly disabled = signal(false);
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const root = fixture.nativeElement as HTMLElement;
  const fieldset = root.querySelector('fieldset') as HTMLFieldSetElement;
  const radios = Array.from(root.querySelectorAll('input')) as HTMLInputElement[];
  return { fixture, host: fixture.componentInstance, root, fieldset, radios };
}

describe('RadioGroup', () => {
  it('is a fieldset whose legend asks the question, with native radios sharing a name', async () => {
    const { fieldset, radios } = await render();
    expect(fieldset.classList).toContain('radio-group');
    expect(fieldset.querySelector('legend')?.textContent?.trim()).toBe('Run on');
    expect(radios.map((r) => r.type)).toEqual(['radio', 'radio', 'radio']);
    expect(new Set(radios.map((r) => r.name)).size).toBe(1);
    expect(radios[0].name).toBeTruthy();
    expect(radios[0].closest('label')?.classList).toContain('choice');
    expect(radios[0].closest('label')?.querySelector('.choice__help')?.textContent).toBe(
      'The first one with a free slot claims it.',
    );
    expect(radios[2].disabled).toBe(true);
  });

  it('binds the chosen value both ways', async () => {
    const { fixture, host, radios } = await render();
    expect(radios[0].checked).toBe(true);
    radios[1].click();
    await fixture.whenStable();
    expect(host.runOn()).toBe('self');
    host.runOn.set('any');
    await fixture.whenStable();
    expect(radios[0].checked).toBe(true);
    expect(radios[1].checked).toBe(false);
  });

  it('lays options out vertically by default, horizontally on request', async () => {
    const { fixture, host, root } = await render();
    const options = root.querySelector('.radio-group__options') as HTMLElement;
    expect(options.classList).not.toContain('radio-group__options--horizontal');
    host.orientation.set('horizontal');
    await fixture.whenStable();
    expect(options.classList).toContain('radio-group__options--horizontal');
  });

  it('disables every option', async () => {
    const { fixture, host, fieldset } = await render();
    host.disabled.set(true);
    await fixture.whenStable();
    expect(fieldset.disabled).toBe(true);
  });
});
