import { TestBed } from '@angular/core/testing';
import { StatusLabel } from './status-label';

describe('StatusLabel', () => {
  it('says the status in words, toned by a modifier', async () => {
    const fixture = TestBed.createComponent(StatusLabel);
    fixture.componentRef.setInput('status', 'Succeeded');
    await fixture.whenStable();
    const host = fixture.nativeElement as HTMLElement;
    expect(host.classList).toContain('status-label');
    expect(host.classList).toContain('status-label--succeeded');
    expect(host.textContent?.trim()).toBe('Succeeded');
  });

  it('shows "Cancelling…" while a cancel is in flight', async () => {
    const fixture = TestBed.createComponent(StatusLabel);
    fixture.componentRef.setInput('status', 'Cancelling');
    await fixture.whenStable();
    const host = fixture.nativeElement as HTMLElement;
    expect(host.classList).toContain('status-label--cancelling');
    expect(host.textContent?.trim()).toBe('Cancelling…');
  });
});
