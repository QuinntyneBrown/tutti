// Traces to: design system "Breadcrumb" (APG breadcrumb: nav, ordered list, aria-current)
import { TestBed } from '@angular/core/testing';
import { Breadcrumb, type BreadcrumbItem } from './breadcrumb';

const TRAIL: BreadcrumbItem[] = [
  { label: 'Studio', href: '/' },
  { label: 'Jobs', href: '/jobs' },
  { label: 'Implement CSV invoice export endpoint' },
];

async function render(items = TRAIL) {
  const fixture = TestBed.createComponent(Breadcrumb);
  fixture.componentRef.setInput('items', items);
  await fixture.whenStable();
  return { fixture, el: fixture.nativeElement as HTMLElement };
}

describe('Breadcrumb', () => {
  it('is a nav labelled "Breadcrumb" holding an ordered list', async () => {
    const { el } = await render();
    const nav = el.querySelector('nav') as HTMLElement;
    expect(nav.getAttribute('aria-label')).toBe('Breadcrumb');
    expect(nav.querySelector('ol.breadcrumb')).not.toBeNull();
    expect(nav.querySelectorAll('li')).toHaveLength(3);
  });

  it('links the ancestors and marks the last item as the current page', async () => {
    const { el } = await render();
    const links = Array.from(el.querySelectorAll<HTMLAnchorElement>('li a'));
    expect(links.map((a) => a.getAttribute('href'))).toEqual(['/', '/jobs']);
    const current = el.querySelector('[aria-current="page"]') as HTMLElement;
    expect(current.tagName).toBe('SPAN');
    expect(current.textContent?.trim()).toBe('Implement CSV invoice export endpoint');
  });

  it('marks the parent, the item kept with a back arrow on small screens', async () => {
    const { el } = await render();
    const items = el.querySelectorAll('li');
    expect(items[1].classList).toContain('breadcrumb__item--parent');
    expect(items[0].classList).not.toContain('breadcrumb__item--parent');
    expect(items[1].querySelector('.breadcrumb__back')?.getAttribute('aria-hidden')).toBe('true');
  });

  it('emits navigate for an ancestor', async () => {
    const { fixture, el } = await render();
    const seen: string[] = [];
    fixture.componentInstance.navigate.subscribe(({ item, event }) => {
      event.preventDefault();
      seen.push(item.label);
    });
    el.querySelector<HTMLAnchorElement>('li a')!.click();
    expect(seen).toEqual(['Studio']);
  });
});
