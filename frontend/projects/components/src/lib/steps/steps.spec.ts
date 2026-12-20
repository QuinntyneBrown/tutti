// Traces to: design system "Steps" (MP TrustGuide Steps: numbered steps and a note), L2-077 AC4 (numbered device steps)
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { StepItem, Steps } from './steps';

@Component({
  imports: [Steps, StepItem],
  templateUrl: './steps.spec.host.html',
})
class Host {
  readonly note = signal("Step 3 is easy to miss. Without it, the web app won't connect.");
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  document.body.appendChild(fixture.nativeElement);
  await fixture.whenStable();
  return { fixture, el: fixture.nativeElement as HTMLElement };
}

describe('Steps', () => {
  afterEach(() => document.body.replaceChildren());

  it('is an ordered list of steps, numbered by the list itself', async () => {
    const { el } = await render();
    const list = el.querySelector('tutti-steps ol') as HTMLOListElement;
    expect(list.classList).toContain('steps__list');
    expect(list.getAttribute('role')).toBe('list');
    const items = Array.from(list.children);
    expect(items.map((i) => i.tagName)).toEqual(['LI', 'LI', 'LI']);
    expect(items.every((i) => i.classList.contains('steps__item'))).toBe(true);
    expect(getComputedStyle(items[2], '::before').content).toContain('counter');
    expect(items[0].textContent).not.toMatch(/^\s*1/);
    // The text and its mono address stay in one span, so they wrap together as one paragraph.
    expect(items[0].children.length).toBe(1);
    expect(items[0].querySelector('.steps__text .trust__mono')).not.toBeNull();
  });

  it('shows the note under the list, and none when there is no note', async () => {
    const { fixture, el } = await render();
    const note = el.querySelector('tutti-steps > .steps__note');
    expect(note?.textContent?.trim()).toBe("Step 3 is easy to miss. Without it, the web app won't connect.");
    fixture.componentInstance.note.set('');
    await fixture.whenStable();
    expect(el.querySelector('.steps__note')).toBeNull();
  });
});
