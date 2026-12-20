// Traces to: L2-076 AC7 (the Network section's parts), L2-076 AC8, the design system's Settings section page
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Skeleton } from '../skeleton/skeleton';
import { SettingsSection } from './settings-section';

@Component({
  imports: [SettingsSection, Skeleton],
  templateUrl: './settings-section.spec.host.html',
})
class Host {}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  return Array.from(fixture.nativeElement.querySelectorAll('section')) as HTMLElement[];
}

describe('SettingsSection', () => {
  it('is a region named by its h2, with the hint and the content', async () => {
    const [address] = await render();
    const heading = address.querySelector('h2')!;
    expect(heading.textContent?.trim()).toBe('Address');
    expect(address.getAttribute('aria-labelledby')).toBe(heading.id);
    expect(address.querySelector('.settings-section__hint')?.textContent?.trim()).toBe("Put this in a client's settings, with its token.");
    expect(address.querySelector('.settings-section__body .content')?.textContent).toContain('adas-macbook-pro.local');
  });

  it('the last part has no padding under it, and a part without a hint shows none', async () => {
    const [address, access] = await render();
    expect(access.classList).toContain('settings-section--last');
    expect(address.classList).not.toContain('settings-section--last');
    expect(access.querySelector('.settings-section__hint')).toBeNull();
  });

  it('while loading shows skeletons in place of the heading and is not named', async () => {
    const [, , loading] = await render();
    expect(loading.querySelector('h2')).toBeNull();
    expect(loading.querySelectorAll('.settings-section__intro tutti-skeleton').length).toBe(2);
    expect(loading.hasAttribute('aria-labelledby')).toBe(false);
  });
});
