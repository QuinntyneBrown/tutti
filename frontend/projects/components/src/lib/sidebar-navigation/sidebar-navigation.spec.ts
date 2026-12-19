// Traces to: design system "Sidebar navigation" (nav landmark, aria-current, counts with names)
import { TestBed } from '@angular/core/testing';
import { SidebarNavigation, type SidebarGroup } from './sidebar-navigation';

const GROUPS: SidebarGroup[] = [
  {
    label: 'Factory',
    links: [
      { label: 'Board', href: '/', icon: 'plus', current: true },
      { label: 'Computers', href: '/computers' },
    ],
  },
  {
    label: 'This computer',
    links: [{ label: 'History', href: '/history', count: 3, countLabel: '3 new' }],
  },
];

async function render(open = false) {
  const fixture = TestBed.createComponent(SidebarNavigation);
  fixture.componentRef.setInput('groups', GROUPS);
  fixture.componentRef.setInput('open', open);
  await fixture.whenStable();
  return { fixture, el: fixture.nativeElement as HTMLElement };
}

describe('SidebarNavigation', () => {
  it('is a nav landmark labelled "Main" with the .sidebar block', async () => {
    const { el } = await render();
    const nav = el.querySelector('nav') as HTMLElement;
    expect(nav.classList).toContain('sidebar');
    expect(nav.getAttribute('aria-label')).toBe('Main');
    expect(nav.getAttribute('data-open')).toBe('false');
  });

  it('shows group headings as text and links in order', async () => {
    const { el } = await render(true);
    expect(el.querySelector('nav')!.getAttribute('data-open')).toBe('true');
    const groups = Array.from(el.querySelectorAll('.sidebar__group')).map((g) => g.textContent?.trim());
    expect(groups).toEqual(['Factory', 'This computer']);
    expect(el.querySelector('h1, h2, h3')).toBeNull();
    const links = Array.from(el.querySelectorAll<HTMLAnchorElement>('a.nav-link'));
    expect(links.map((a) => a.getAttribute('href'))).toEqual(['/', '/computers', '/history']);
  });

  it('marks the current page and draws icons decoratively', async () => {
    const { el } = await render();
    const links = el.querySelectorAll<HTMLAnchorElement>('a.nav-link');
    expect(links[0].getAttribute('aria-current')).toBe('page');
    expect(links[1].hasAttribute('aria-current')).toBe(false);
    expect(links[0].querySelector('tutti-icon')?.getAttribute('aria-hidden')).toBe('true');
    expect(links[1].querySelector('tutti-icon')).toBeNull();
  });

  it('gives a count badge its meaningful name', async () => {
    const { el } = await render();
    const badge = el.querySelector('.badge--count') as HTMLElement;
    expect(badge.textContent?.trim()).toBe('3');
    expect(badge.getAttribute('aria-label')).toBe('3 new');
  });

  it('emits navigate with the link and the click', async () => {
    const { fixture, el } = await render();
    const seen: string[] = [];
    fixture.componentInstance.navigate.subscribe(({ link, event }) => {
      event.preventDefault();
      seen.push(link.href);
    });
    el.querySelectorAll<HTMLAnchorElement>('a.nav-link')[1].click();
    expect(seen).toEqual(['/computers']);
  });
});
