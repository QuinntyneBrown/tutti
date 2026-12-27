// Traces to: L2-298 AC3
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TouchCount } from './touch-count';

@Component({ imports: [TouchCount], templateUrl: './touch-count.spec.host.html' })
class Host {}

describe('TouchCount', () => {
  it('shows the number and its label, red only when something failed', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const [failed, none] = (fixture.nativeElement as HTMLElement).querySelectorAll('a');
    expect(failed.textContent?.replace(/\s+/g, ' ').trim()).toMatch(/^3 ?Failed$/);
    expect(failed.classList).toContain('touch-count--bad');
    expect(none.classList).not.toContain('touch-count--bad');
  });
});
