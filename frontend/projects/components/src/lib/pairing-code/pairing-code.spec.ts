// Traces to: L2-304 AC1 and AC2 (the code, how long it works), the design system's Pairing code page
import { TestBed } from '@angular/core/testing';
import { PairingCode } from './pairing-code';

describe('PairingCode', () => {
  beforeEach(() => vi.useFakeTimers({ now: Date.parse('2026-12-27T09:00:00Z') }));
  afterEach(() => vi.useRealTimers());

  it('shows the address, the code in two groups and the time left, and says when it is over', () => {
    const fixture = TestBed.createComponent(PairingCode);
    fixture.componentRef.setInput('code', '482913');
    fixture.componentRef.setInput('address', 'https://adas-macbook-pro.local:7443');
    fixture.componentRef.setInput('expiresAt', '2026-12-27T09:04:32Z');
    const said: string[] = [];
    fixture.componentInstance.expired.subscribe(() => said.push('expired'));
    fixture.componentInstance.cancelled.subscribe(() => said.push('cancelled'));
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('code')?.textContent).toBe('https://adas-macbook-pro.local:7443');
    expect(el.querySelector('[aria-hidden="true"]')?.textContent).toBe('482 913');
    expect(el.querySelector('.visually-hidden')?.textContent).toBe('4 8 2 9 1 3');
    expect(el.textContent).toContain('for another 4:32.');

    el.querySelector('button')!.click();
    vi.advanceTimersByTime(27_000);
    fixture.detectChanges();
    expect(el.textContent).toContain('for another 4:05.');
    expect(said).toEqual(['cancelled']);
    vi.advanceTimersByTime(300_000);
    fixture.detectChanges();
    expect(said).toEqual(['cancelled', 'expired']);
  });
});
