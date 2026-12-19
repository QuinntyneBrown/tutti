// Traces to: design system drawer page (__section, --ruled, __section-title).
import { TestBed } from '@angular/core/testing';
import { DrawerSection } from './drawer-section';

async function render(heading?: string, ruled = false) {
  const fixture = TestBed.createComponent(DrawerSection);
  if (heading) fixture.componentRef.setInput('heading', heading);
  fixture.componentRef.setInput('ruled', ruled);
  await fixture.whenStable();
  return fixture.nativeElement as HTMLElement;
}

describe('DrawerSection', () => {
  it('is a drawer__section with an h3 title', async () => {
    const el = await render('Attempts');
    expect(el.classList).toContain('drawer__section');
    expect(el.classList).not.toContain('drawer__section--ruled');
    expect(el.querySelector('h3.drawer__section-title')!.textContent).toContain('Attempts');
  });

  it('is ruled on request and may have no title', async () => {
    const el = await render(undefined, true);
    expect(el.classList).toContain('drawer__section--ruled');
    expect(el.querySelector('.drawer__section-title')).toBeNull();
  });
});
