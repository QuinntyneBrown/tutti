// Traces to: L2-040 AC3 (join code masked, revealed for 60 s, copied), the design system's Settings parts page
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { JoinCode } from './join-code';

@Component({
  imports: [JoinCode],
  templateUrl: './join-code.spec.host.html',
})
class Host {
  readonly code = 'STUD-IO7K-9XQ2';
  copies = 0;
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const block = fixture.nativeElement.querySelector('tutti-join-code') as HTMLElement;
  const value = block.querySelector('.join-code__value') as HTMLElement;
  const [reveal, copy] = Array.from(block.querySelectorAll('button')) as HTMLButtonElement[];
  return { fixture, host: fixture.componentInstance, block, value, reveal, copy };
}

describe('JoinCode', () => {
  afterEach(() => {
    vi.useRealTimers();
  });

  it('shows the code masked, keeping the dashes', async () => {
    const { block, value, reveal, copy } = await render();
    expect(block.classList).toContain('join-code');
    expect(value.tagName).toBe('CODE');
    expect(value.textContent?.trim()).toBe('••••-••••-••••');
    expect(reveal.textContent?.trim()).toBe('Reveal');
    expect(copy.textContent?.trim()).toBe('Copy');
  });

  it('reveals the code for 60 seconds, or until Hide', async () => {
    const { fixture, value, reveal } = await render();
    vi.useFakeTimers();
    reveal.click();
    fixture.detectChanges();
    expect(value.textContent?.trim()).toBe('STUD-IO7K-9XQ2');
    expect(reveal.textContent?.trim()).toBe('Hide');

    vi.advanceTimersByTime(59_000);
    fixture.detectChanges();
    expect(value.textContent?.trim()).toBe('STUD-IO7K-9XQ2');
    vi.advanceTimersByTime(1_000);
    fixture.detectChanges();
    expect(value.textContent?.trim()).toBe('••••-••••-••••');

    reveal.click();
    fixture.detectChanges();
    reveal.click();
    fixture.detectChanges();
    expect(value.textContent?.trim()).toBe('••••-••••-••••');
  });

  it('copies the real code to the clipboard, even while masked', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined);
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    const { fixture, host, copy } = await render();
    copy.click();
    await fixture.whenStable();
    expect(writeText).toHaveBeenCalledWith('STUD-IO7K-9XQ2');
    expect(host.copies).toBe(1);
  });
});
