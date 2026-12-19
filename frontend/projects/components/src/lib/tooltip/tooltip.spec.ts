// Traces to: design system components/tooltip.html (role="tooltip", shown on hover and focus, Esc hides it)
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Tooltip } from './tooltip';

@Component({
  imports: [Tooltip],
  templateUrl: './tooltip.spec.host.html',
})
class Host {}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const root = fixture.nativeElement as HTMLElement;
  const wrapper = root.querySelector('tutti-tooltip') as HTMLElement;
  return {
    fixture,
    wrapper,
    trigger: wrapper.querySelector('button') as HTMLButtonElement,
    bubble: wrapper.querySelector('[role="tooltip"]') as HTMLElement,
  };
}

describe('Tooltip', () => {
  it('wraps its trigger and holds a role="tooltip" bubble with the text and shortcut', async () => {
    const { wrapper, bubble } = await render();
    expect(wrapper.classList).toContain('has-tooltip');
    expect(bubble.classList).toContain('tooltip');
    expect(bubble.textContent?.replace(/\s+/g, ' ').trim()).toBe('Copy code C');
    expect(bubble.querySelector('kbd.tooltip__shortcut')?.textContent).toBe('C');
  });

  it('describes its trigger when asked to (the trigger\'s own name usually matches)', async () => {
    const { trigger, bubble } = await render();
    expect(bubble.id).toMatch(/^tutti-tooltip-\d+$/);
    expect(trigger.getAttribute('aria-describedby')).toBe(bubble.id);
  });

  it('Esc hides it without moving focus, until the pointer or focus leaves', async () => {
    const { fixture, wrapper, trigger } = await render();
    trigger.focus();
    trigger.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    await fixture.whenStable();
    expect(wrapper.classList).toContain('has-tooltip--dismissed');
    expect(document.activeElement).toBe(trigger);

    wrapper.dispatchEvent(new FocusEvent('focusout'));
    await fixture.whenStable();
    expect(wrapper.classList).not.toContain('has-tooltip--dismissed');
  });
});
