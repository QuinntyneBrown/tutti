// Traces to: design system components/chip.html (a toggleable label, <button aria-pressed>)
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Chip } from './chip';

@Component({
  imports: [Chip],
  templateUrl: './chip.spec.host.html',
})
class Host {
  readonly mine = signal(false);
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const [chip, disabled] = Array.from(
    fixture.nativeElement.querySelectorAll('button'),
  ) as HTMLButtonElement[];
  return { fixture, host: fixture.componentInstance, chip, disabled };
}

describe('Chip', () => {
  it('is a native button of type "button" with the .chip block and aria-pressed', async () => {
    const { chip } = await render();
    expect(chip.type).toBe('button');
    expect(chip.classList).toContain('chip');
    expect(chip.getAttribute('aria-pressed')).toBe('false');
  });

  it('toggles on click and writes back through two-way binding', async () => {
    const { fixture, host, chip } = await render();
    chip.click();
    await fixture.whenStable();
    expect(chip.getAttribute('aria-pressed')).toBe('true');
    expect(host.mine()).toBe(true);

    chip.click();
    await fixture.whenStable();
    expect(host.mine()).toBe(false);
  });

  it('follows the bound value', async () => {
    const { fixture, host, chip } = await render();
    host.mine.set(true);
    await fixture.whenStable();
    expect(chip.getAttribute('aria-pressed')).toBe('true');
  });

  it('honours disabled', async () => {
    const { disabled } = await render();
    expect(disabled.disabled).toBe(true);
  });
});
