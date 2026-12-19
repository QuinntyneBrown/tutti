// Traces to: design system components/button-group.html (role="group" with a label; aria-pressed buttons)
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ButtonGroup, ButtonGroupOption } from './button-group';

@Component({
  imports: [ButtonGroup],
  templateUrl: './button-group.spec.host.html',
})
class Host {
  readonly options: ButtonGroupOption[] = [
    { value: '1h', label: '1 h' },
    { value: '24h', label: '24 h' },
    { value: '7d', label: '7 days', disabled: true },
  ];
  readonly range = signal('24h');
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const root = fixture.nativeElement as HTMLElement;
  const group = root.querySelector('tutti-button-group') as HTMLElement;
  const buttons = Array.from(group.querySelectorAll('button')) as HTMLButtonElement[];
  return { fixture, host: fixture.componentInstance, group, buttons };
}

describe('ButtonGroup', () => {
  it('is a labelled group of joined native buttons', async () => {
    const { group, buttons } = await render();
    expect(group.classList).toContain('button-group');
    expect(group.getAttribute('role')).toBe('group');
    expect(group.getAttribute('aria-label')).toBe('Range');
    expect(buttons.map((b) => b.textContent?.trim())).toEqual(['1 h', '24 h', '7 days']);
    for (const button of buttons) {
      expect(button.type).toBe('button');
      expect(button.classList).toContain('button-group__button');
    }
  });

  it('marks the chosen button pressed', async () => {
    const { buttons } = await render();
    expect(buttons.map((b) => b.getAttribute('aria-pressed'))).toEqual(['false', 'true', 'false']);
  });

  it('pressing a button chooses it and writes back through two-way binding', async () => {
    const { fixture, host, buttons } = await render();
    buttons[0].click();
    await fixture.whenStable();
    expect(host.range()).toBe('1h');
    expect(buttons[0].getAttribute('aria-pressed')).toBe('true');
    expect(buttons[1].getAttribute('aria-pressed')).toBe('false');
  });

  it('honours a disabled option', async () => {
    const { buttons } = await render();
    expect(buttons[2].disabled).toBe(true);
  });
});
