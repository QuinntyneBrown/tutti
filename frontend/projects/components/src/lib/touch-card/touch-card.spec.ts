// Traces to: L2-297 AC3, L2-298 AC1
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TouchCard } from './touch-card';

@Component({ imports: [TouchCard], templateUrl: './touch-card.spec.host.html' })
class Host {}

describe('TouchCard', () => {
  it('is one target on a link or a button, and a plain fact elsewhere', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const host = fixture.nativeElement as HTMLElement;
    const link = host.querySelector('a')!;
    expect(link.textContent).toContain('Staging release');
    expect(link.textContent).toContain('Waiting');
    expect(link.classList).toContain('touch-card--attention');
    expect(link.querySelector('.touch-card__icon--warn')).not.toBeNull();
    expect(host.querySelector('button')!.type).toBe('button');
    expect(host.querySelectorAll('.touch-card__more')).toHaveLength(2);
    expect(host.querySelector('div[tutti-touch-card] .touch-card__more')).toBeNull();
  });
});
