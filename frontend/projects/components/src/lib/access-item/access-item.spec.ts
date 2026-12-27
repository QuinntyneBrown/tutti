// Traces to: L2-076 AC2, AC7 (Who can connect: the Home network switch, Turning on…, Saved, and Internet always refused), the design system's Access list page
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { AccessList } from '../access-list/access-list';
import { AccessItem } from './access-item';

@Component({
  imports: [AccessList, AccessItem],
  templateUrl: './access-item.spec.host.html',
})
class Host {
  readonly on = signal(false);
  readonly busy = signal(false);
  readonly saved = signal('');
  readonly requests: boolean[] = [];
  removed = false;
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const list = fixture.nativeElement.querySelector('ul') as HTMLElement;
  const [home, internet] = Array.from(list.querySelectorAll('li')) as HTMLElement[];
  const update = async (change: { on?: boolean; busy?: boolean; saved?: string }) => {
    const host = fixture.componentInstance;
    if (change.on !== undefined) host.on.set(change.on);
    if (change.busy !== undefined) host.busy.set(change.busy);
    if (change.saved !== undefined) host.saved.set(change.saved);
    await fixture.whenStable();
  };
  return { fixture, list, home, internet, update, toggle: home.querySelector('[role="switch"]') as HTMLButtonElement };
}

describe('AccessList and AccessItem', () => {
  it('a switch row: heading, what it means, Off and a switch named by its label', async () => {
    const { list, home, toggle } = await render();
    expect(list.classList).toContain('access-list');
    expect(home.querySelector('.access-list__heading')?.textContent?.trim()).toBe('Home network');
    expect(home.querySelector('.access-list__description')?.textContent).toContain('Only programs on this computer can send jobs.');
    expect(home.querySelector('.access-list__state')?.textContent?.trim()).toBe('Off');
    expect(home.querySelector('.access-list__state')?.getAttribute('aria-hidden')).toBe('true');
    expect(toggle.getAttribute('aria-label')).toBe('Home-network access');
    expect(toggle.getAttribute('aria-checked')).toBe('false');
  });

  it('asks to turn on without turning on by itself, and shows On when told', async () => {
    const { fixture, home, toggle, update } = await render();
    toggle.click();
    expect(fixture.componentInstance.requests).toEqual([true]);
    expect(toggle.getAttribute('aria-checked')).toBe('false');

    await update({ on: true });
    expect(toggle.getAttribute('aria-checked')).toBe('true');
    expect(home.querySelector('.access-list__state')?.textContent?.trim()).toBe('On');
  });

  it('while busy: dimmed, aria-busy, "Turning on…" in the live region, and presses are ignored', async () => {
    const { fixture, home, toggle, update } = await render();
    await update({ on: true, busy: true });
    const control = home.querySelector('.access-list__control')!;
    expect(control.classList).toContain('access-list__control--busy');
    expect(control.getAttribute('aria-busy')).toBe('true');
    expect(home.querySelector('[aria-live="polite"]')?.textContent?.trim()).toBe('Turning on…');
    expect(toggle.disabled).toBe(false);

    toggle.click();
    expect(fixture.componentInstance.requests).toEqual([]);
  });

  it('when saved, says so in the live region', async () => {
    const { home, update } = await render();
    await update({ on: true, saved: 'Saved. Home-network access is on.' });
    expect(home.querySelector('[aria-live="polite"] .access-list__saved')?.textContent?.trim()).toBe('Saved. Home-network access is on.');
    expect(home.querySelector('.access-list__control')?.hasAttribute('aria-busy')).toBe(false);
  });

  it('a fixed row has its answer on the surface ground and no switch', async () => {
    const { internet } = await render();
    expect(internet.classList).toContain('access-list__item--fixed');
    expect(internet.querySelector('.access-list__answer')?.textContent?.trim()).toBe('Refused');
    expect(internet.querySelector('[role="switch"]')).toBeNull();
    expect(internet.querySelector('[aria-live]')).toBeNull();
  });

  // L2-304 AC5
  it('a row with an action has a button named after the row, and no switch', async () => {
    const { fixture, list } = await render();
    const row = list.querySelector('li:last-child')!;
    const button = row.querySelector('button')!;
    expect(button.textContent?.trim()).toBe('Remove');
    expect(button.getAttribute('aria-label')).toBe('Remove Android tablet');
    expect(row.querySelector('[role="switch"], [aria-live]')).toBeNull();
    button.click();
    expect(fixture.componentInstance.removed).toBe(true);
  });
});
