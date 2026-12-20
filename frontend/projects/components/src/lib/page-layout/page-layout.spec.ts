// Traces to: L2-038 (the job's own page, with a Jobs link back), the design system's Page layout page
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { PageLayout } from './page-layout';

@Component({
  imports: [PageLayout],
  templateUrl: './page-layout.spec.host.html',
})
class Host {
  backs = 0;
  onBack(e: MouseEvent) {
    e.preventDefault();
    this.backs++;
  }
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  return { fixture, host: fixture.componentInstance, root: fixture.nativeElement as HTMLElement };
}

describe('PageLayout', () => {
  it('bars the page with the back link, the lockup, the factory name and the theme toggle', async () => {
    const { root } = await render();
    const bar = root.querySelector('header.page-layout__bar')!;
    const back = bar.querySelector('a.page-layout__back') as HTMLAnchorElement;
    expect(back.getAttribute('href')).toBe('/jobs?status=running');
    expect(back.textContent?.trim()).toBe('Jobs');
    expect(back.querySelector('tutti-icon')?.getAttribute('aria-hidden')).toBe('true');
    expect(bar.querySelector('tutti-lockup')).not.toBeNull();
    expect(bar.querySelector('.page-layout__title')?.textContent?.trim()).toBe('Studio');
    expect(bar.querySelector('tutti-theme-toggle')).not.toBeNull();
    // The back link comes first, as in the Job Detail design.
    expect(bar.firstElementChild).toBe(back);
  });

  it('puts the content in the main landmark, the skip link target', async () => {
    const { root } = await render();
    const main = root.querySelector('main')!;
    expect(main.id).toBe('main');
    expect(main.getAttribute('tabindex')).toBe('-1');
    expect(main.querySelector('.page-layout__content .host-content')?.textContent).toBe('Job');
  });

  it('emits back on a plain click, so the app can route', async () => {
    const { root, host } = await render();
    (root.querySelector('a.page-layout__back') as HTMLAnchorElement).click();
    expect(host.backs).toBe(1);
  });
});
