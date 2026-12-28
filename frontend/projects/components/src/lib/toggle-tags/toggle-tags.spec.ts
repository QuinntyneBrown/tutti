// Traces to: L2-040 (labels), the design system's Settings parts page
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ToggleTags } from './toggle-tags';

@Component({
  imports: [ToggleTags],
  templateUrl: './toggle-tags.spec.host.html',
})
class Host {
  readonly computers = ['studio', 'laptop', 'desktop', 'mini'];
  readonly taken = signal<readonly string[]>(['studio', 'laptop', 'desktop']);
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const group = fixture.nativeElement.querySelector('tutti-toggle-tags') as HTMLElement;
  const tags = Array.from(group.querySelectorAll('button')) as HTMLButtonElement[];
  return { fixture, host: fixture.componentInstance, group, tags };
}

describe('ToggleTags', () => {
  it('is a labelled group of aria-pressed buttons', async () => {
    const { group, tags } = await render();
    expect(group.classList).toContain('toggle-tags');
    expect(group.getAttribute('role')).toBe('group');
    expect(group.getAttribute('aria-label')).toBe('Labels');
    expect(tags.map((t) => t.className)).toEqual(Array(4).fill('toggle-tag'));
    expect(tags.map((t) => t.getAttribute('aria-pressed'))).toEqual([
      'true',
      'true',
      'true',
      'false',
    ]);
  });

  it('toggles a label on and off, keeping the options order', async () => {
    const { fixture, host, tags } = await render();
    tags[3].click();
    await fixture.whenStable();
    expect(host.taken()).toEqual(['studio', 'laptop', 'desktop', 'mini']);
    tags[0].click();
    await fixture.whenStable();
    expect(host.taken()).toEqual(['laptop', 'desktop', 'mini']);
    expect(tags[0].getAttribute('aria-pressed')).toBe('false');
  });
});
