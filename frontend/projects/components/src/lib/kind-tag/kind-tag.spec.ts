import { TestBed } from '@angular/core/testing';
import { KindTag } from './kind-tag';

describe('KindTag', () => {
  it('shows the kind as a quiet mono tag', async () => {
    const fixture = TestBed.createComponent(KindTag);
    fixture.componentRef.setInput('kind', 'implement');
    await fixture.whenStable();
    const host = fixture.nativeElement as HTMLElement;
    expect(host.classList).toContain('kind-tag');
    expect(host.textContent?.trim()).toBe('implement');
  });
});
