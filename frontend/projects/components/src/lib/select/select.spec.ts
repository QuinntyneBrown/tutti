// Traces to: L2-038 (computer filter), L2-056 AC2, the design system's Select page
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Select, SelectOption } from './select';

@Component({
  imports: [Select],
  templateUrl: './select.spec.host.html',
})
class Host {
  readonly computers: readonly SelectOption[] = [
    { value: 'all', label: 'all computers' },
    { value: 'studio' },
    { value: 'laptop' },
  ];
  readonly computer = signal('studio');
  readonly invalid = signal(false);
  readonly disabled = signal(false);
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const select = fixture.nativeElement.querySelector('select') as HTMLSelectElement;
  return { fixture, host: fixture.componentInstance, select };
}

describe('Select', () => {
  it('is a native select with the select block and its size and mono modifiers', async () => {
    const { select } = await render();
    expect(select.classList).toContain('select');
    expect(select.classList).toContain('select--sm');
    expect(select.classList).toContain('select--mono');
    expect(select.getAttribute('aria-label')).toBe('Computer');
  });

  it('lists its options, using the value when there is no label', async () => {
    const { select } = await render();
    const options = Array.from(select.options).map((o) => [o.value, o.textContent?.trim()]);
    expect(options).toEqual([
      ['all', 'all computers'],
      ['studio', 'studio'],
      ['laptop', 'laptop'],
    ]);
  });

  it('binds its value both ways', async () => {
    const { fixture, host, select } = await render();
    expect(select.value).toBe('studio');
    select.value = 'laptop';
    select.dispatchEvent(new Event('change'));
    expect(host.computer()).toBe('laptop');
    host.computer.set('all');
    await fixture.whenStable();
    expect(select.value).toBe('all');
  });

  it('shows invalid and disabled', async () => {
    const { fixture, host, select } = await render();
    host.invalid.set(true);
    host.disabled.set(true);
    await fixture.whenStable();
    expect(select.getAttribute('aria-invalid')).toBe('true');
    expect(select.disabled).toBe(true);
  });
});
