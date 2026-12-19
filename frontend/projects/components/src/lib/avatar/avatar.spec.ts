// Traces to: design system components/avatar.html (initials or an icon in a rounded tile)
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Avatar } from './avatar';

@Component({
  imports: [Avatar],
  templateUrl: './avatar.spec.host.html',
})
class Host {}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const root = fixture.nativeElement as HTMLElement;
  return {
    decorative: root.querySelector('.decorative') as HTMLElement,
    named: root.querySelector('.named') as HTMLElement,
    photo: root.querySelector('.photo') as HTMLElement,
  };
}

describe('Avatar', () => {
  it('is a decorative .avatar tile showing its initials', async () => {
    const { decorative } = await render();
    expect(decorative.classList).toContain('avatar');
    expect(decorative.classList).toContain('avatar--md');
    expect(decorative.getAttribute('aria-hidden')).toBe('true');
    expect(decorative.textContent?.trim()).toBe('AM');
  });

  it('with a label is an image named by it, in the chosen size', async () => {
    const { named } = await render();
    expect(named.getAttribute('role')).toBe('img');
    expect(named.getAttribute('aria-label')).toBe('Ada Moss');
    expect(named.hasAttribute('aria-hidden')).toBe(false);
    expect(named.classList).toContain('avatar--lg');
  });

  it('shows a picture in place of the initials when given a source', async () => {
    const { photo } = await render();
    const img = photo.querySelector('img.avatar__image') as HTMLImageElement;
    expect(img.getAttribute('src')).toBe('/ada.png');
    expect(img.getAttribute('alt')).toBe('');
    expect(photo.textContent?.trim()).toBe('');
    expect(photo.classList).toContain('avatar--sm');
  });
});
