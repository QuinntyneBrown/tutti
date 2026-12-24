// Traces to: L2-040 (Accept jobs from the factory), L2-049, the design system's Settings parts page
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { SettingRow } from './setting-row';

@Component({
  imports: [SettingRow],
  templateUrl: './setting-row.spec.host.html',
})
class Host {
  readonly accept = signal(true);
  readonly manual = signal(false);
  readonly ariaLabel = signal('');
  readonly requests: boolean[] = [];
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const row = fixture.nativeElement.querySelector('tutti-setting-row') as HTMLElement;
  const control = row.querySelector('[role="switch"]') as HTMLButtonElement;
  return { fixture, host: fixture.componentInstance, row, control };
}

describe('SettingRow', () => {
  it('is the setting-row block: title, help and a switch named by the title', async () => {
    const { row, control } = await render();
    expect(row.classList).toContain('setting-row');
    expect(row.querySelector('.setting-row__title')?.textContent?.trim()).toBe(
      'Accept jobs from Studio',
    );
    expect(row.querySelector('.setting-row__help')?.textContent?.trim()).toBe(
      'Pausing never stops a running job.',
    );
    expect(control.getAttribute('aria-label')).toBe('Accept jobs from Studio');
    expect(control.getAttribute('aria-checked')).toBe('true');
  });

  it('turns the setting off and on', async () => {
    const { fixture, host, control } = await render();
    control.click();
    await fixture.whenStable();
    expect(host.accept()).toBe(false);
  });

  it('in manual mode asks first, so turning on can show the consent dialog', async () => {
    const { fixture, host, control } = await render();
    host.accept.set(false);
    host.manual.set(true);
    await fixture.whenStable();
    control.click();
    await fixture.whenStable();
    expect(host.requests).toEqual([true]);
    expect(host.accept()).toBe(false);
  });

  // L2-263 AC6: optional ariaLabel lets repeated rows share a visible title while naming each switch distinctly.
  it('uses ariaLabel on the switch when provided', async () => {
    const { fixture, host, control } = await render();
    host.ariaLabel.set('Stop codex after a time limit');
    await fixture.whenStable();
    expect(control.getAttribute('aria-label')).toBe('Stop codex after a time limit');
  });
});
