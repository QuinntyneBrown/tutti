// Traces to: design system components/link.html (inline links and text actions)
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Link } from './link';

@Component({
  imports: [Link],
  templateUrl: './link.spec.host.html',
})
class Host {
  clicks = 0;
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const root = fixture.nativeElement as HTMLElement;
  return {
    host: fixture.componentInstance,
    inline: root.querySelector('.inline') as HTMLAnchorElement,
    action: root.querySelector('.action') as HTMLButtonElement,
    join: root.querySelector('.join') as HTMLAnchorElement,
  };
}

describe('Link', () => {
  it('is an underlined inline link on a native <a>', async () => {
    const { inline } = await render();
    expect(inline.classList).toContain('link');
    expect(inline.classList).toContain('link--inline');
    expect(inline.getAttribute('href')).toBe('/help/join-code');
    expect(inline.hasAttribute('type')).toBe(false);
  });

  it('as a text action on a <button>, is of type "button" and clickable', async () => {
    const { host, action } = await render();
    expect(action.classList).toContain('link--action');
    expect(action.type).toBe('button');
    action.click();
    expect(host.clicks).toBe(1);
  });

  it('can end with a hidden arrow ("Join →")', async () => {
    const { join, inline } = await render();
    const arrow = join.querySelector('.link__arrow');
    expect(arrow).not.toBeNull();
    expect(arrow?.querySelector('svg')?.getAttribute('aria-hidden')).toBe('true');
    expect(join.textContent?.trim()).toBe('Join');
    expect(inline.querySelector('.link__arrow')).toBeNull();
  });
});
