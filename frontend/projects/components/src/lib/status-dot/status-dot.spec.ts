import { TestBed } from '@angular/core/testing';
import { StatusDot } from './status-dot';

describe('StatusDot', () => {
  it('is a decorative dot with the state and size as modifiers', async () => {
    const fixture = TestBed.createComponent(StatusDot);
    fixture.componentRef.setInput('state', 'paused');
    await fixture.whenStable();
    const host = fixture.nativeElement as HTMLElement;
    expect(host.getAttribute('aria-hidden')).toBe('true');
    expect(host.classList).toContain('status-dot');
    expect(host.classList).toContain('status-dot--paused');
    expect(host.classList).not.toContain('status-dot--sm');

    fixture.componentRef.setInput('state', 'offline');
    fixture.componentRef.setInput('size', 'sm');
    await fixture.whenStable();
    expect(host.classList).toContain('status-dot--offline');
    expect(host.classList).not.toContain('status-dot--paused');
    expect(host.classList).toContain('status-dot--sm');
  });
});
