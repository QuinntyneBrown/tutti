// Traces to: L2-059 AC2 (Never used), L2-061 (Revoked with its date), the design system's Token status page
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TokenStatus } from './token-status';

@Component({
  imports: [TokenStatus],
  templateUrl: './token-status.spec.host.html',
})
class Host {}

describe('TokenStatus', () => {
  it('names each state in words, with the revoked date', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const [active, never, revoked] = Array.from(fixture.nativeElement.querySelectorAll('tutti-token-status')) as HTMLElement[];
    expect(active.textContent?.trim()).toBe('Active');
    expect(active.classList).toContain('token-status--active');
    expect(never.textContent?.trim()).toBe('Never used');
    expect(never.classList).toContain('token-status--never-used');
    expect(revoked.textContent?.replace(/\s+/g, ' ').trim()).toBe('Revoked 21 Apr 2025');
    expect(revoked.querySelector('.token-status__date')?.textContent).toBe('21 Apr 2025');
  });
});
