// Traces to: L2-076 AC7 (the address with Copy address, and "No address yet"), the design system's Address field page
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { AddressField } from './address-field';

@Component({
  imports: [AddressField],
  templateUrl: './address-field.spec.host.html',
})
class Host {
  readonly address = 'https://adas-macbook-pro.local:7443';
}

async function render() {
  const writeText = vi.fn(() => Promise.resolve());
  Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const [field, empty] = Array.from(fixture.nativeElement.querySelectorAll('tutti-address-field')) as HTMLElement[];
  return { fixture, writeText, field, empty };
}

describe('AddressField', () => {
  it('shows the address in mono with a Copy button named "Copy address" that copies it', async () => {
    const { writeText, field } = await render();
    expect(field.querySelector('code')?.textContent).toBe('https://adas-macbook-pro.local:7443');
    const copy = field.querySelector('button')!;
    expect(copy.textContent?.trim()).toBe('Copy');
    expect(copy.getAttribute('aria-label')).toBe('Copy address');

    copy.click();
    expect(writeText).toHaveBeenCalledWith('https://adas-macbook-pro.local:7443');
  });

  it('without an address reads "No address yet" with what to do, and has nothing to copy', async () => {
    const { empty } = await render();
    expect(empty.classList).toContain('address-field--empty');
    expect(empty.querySelector('.address-field__empty-title')?.textContent?.trim()).toBe('No address yet');
    expect(empty.textContent).toContain('Connect it to Wi-Fi or Ethernet');
    expect(empty.querySelector('button')).toBeNull();
    expect(empty.querySelector('code')).toBeNull();
  });
});
