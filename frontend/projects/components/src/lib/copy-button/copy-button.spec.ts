// Traces to: L2-059 AC2 (Copy in the token dialog), the design system's Copy button page
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { CopyButton } from './copy-button';

@Component({
  imports: [CopyButton],
  templateUrl: './copy-button.spec.host.html',
})
class Host {
  readonly token = 'tutti_Ab3dExampleTokenValue';
  copies = 0;
}

async function render() {
  const writeText = vi.fn(() => Promise.resolve());
  Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const [full, compact] = Array.from(fixture.nativeElement.querySelectorAll('tutti-copy-button')) as HTMLElement[];
  return { fixture, writeText, full, compact, button: full.querySelector('button')! };
}

describe('CopyButton', () => {
  afterEach(() => vi.useRealTimers());

  it('reads "Copy", and copies the text when pressed', async () => {
    const { fixture, writeText, button } = await render();
    expect(button.textContent?.trim()).toBe('Copy');
    expect(button.getAttribute('aria-label')).toBeNull();

    button.click();
    fixture.detectChanges();

    expect(writeText).toHaveBeenCalledWith('tutti_Ab3dExampleTokenValue');
    expect(fixture.componentInstance.copies).toBe(1);
    expect(button.textContent?.trim()).toBe('Copied');
    expect(button.getAttribute('aria-label')).toBe('Copied');
  });

  it('announces the copy politely, then reads "Copy" again after 1.6 s', async () => {
    const { fixture, full, button } = await render();
    vi.useFakeTimers();
    button.click();
    fixture.detectChanges();
    const live = full.querySelector('[aria-live="polite"]')!;
    expect(live.textContent?.trim()).toBe('Token copied to the clipboard');

    vi.advanceTimersByTime(1600);
    fixture.detectChanges();
    expect(button.textContent?.trim()).toBe('Copy');
    expect(live.textContent?.trim()).toBe('');
  });

  it('a fuller name starts with the visible label, and gives way to "Copied"', async () => {
    const { fixture } = await render();
    const named = (fixture.nativeElement.querySelectorAll('tutti-copy-button')[2] as HTMLElement).querySelector('button')!;
    expect(named.textContent?.trim()).toBe('Copy');
    expect(named.getAttribute('aria-label')).toBe('Copy token');

    named.click();
    fixture.detectChanges();
    expect(named.getAttribute('aria-label')).toBe('Copied');
  });

  it('compact is an icon button named by its label', async () => {
    const { compact } = await render();
    const button = compact.querySelector('button')!;
    expect(compact.classList).toContain('copy-button--compact');
    expect(button.textContent?.trim()).toBe('');
    expect(button.getAttribute('aria-label')).toBe('Copy fingerprint');
  });
});
