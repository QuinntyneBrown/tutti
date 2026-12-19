// Traces to: design system "Pagination" (nav, aria-current, aria-disabled ends, named arrows)
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Pagination } from './pagination';

@Component({
  imports: [Pagination],
  templateUrl: './pagination.spec.host.html',
})
class Host {
  readonly page = signal(1);
  readonly pageCount = signal(3);
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const el = fixture.nativeElement as HTMLElement;
  const pages = () =>
    Array.from(el.querySelectorAll<HTMLButtonElement>('.pagination__page')).map((b) =>
      b.textContent?.trim(),
    );
  return { fixture, host: fixture.componentInstance, el, pages };
}

describe('Pagination', () => {
  it('is a nav labelled "Pagination" with a list of page buttons and the current one marked', async () => {
    const { el, pages } = await render();
    expect(el.querySelector('nav')?.getAttribute('aria-label')).toBe('Pagination');
    expect(el.querySelector('nav > ul.pagination')).not.toBeNull();
    expect(pages()).toEqual(['1', '2', '3']);
    const current = el.querySelector('[aria-current="page"]') as HTMLElement;
    expect(current.textContent?.trim()).toBe('1');
  });

  it('names previous and next and disables the end it is at', async () => {
    const { fixture, host, el } = await render();
    const prev = el.querySelector('[aria-label="Previous page"]') as HTMLButtonElement;
    const next = el.querySelector('[aria-label="Next page"]') as HTMLButtonElement;
    expect(prev.getAttribute('aria-disabled')).toBe('true');
    expect(next.hasAttribute('aria-disabled')).toBe(false);
    prev.click();
    expect(host.page()).toBe(1);
    host.page.set(3);
    await fixture.whenStable();
    expect(next.getAttribute('aria-disabled')).toBe('true');
    expect(prev.hasAttribute('aria-disabled')).toBe(false);
  });

  it('moves the page two-way with the page buttons and arrows', async () => {
    const { fixture, host, el } = await render();
    el.querySelectorAll<HTMLButtonElement>('.pagination__page')[1].click();
    await fixture.whenStable();
    expect(host.page()).toBe(2);
    (el.querySelector('[aria-label="Next page"]') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(host.page()).toBe(3);
    (el.querySelector('[aria-label="Previous page"]') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(host.page()).toBe(2);
  });

  it('shortens long ranges with gaps around the current page', async () => {
    const { fixture, host, pages, el } = await render();
    host.pageCount.set(9);
    host.page.set(5);
    await fixture.whenStable();
    expect(pages()).toEqual(['1', '4', '5', '6', '9']);
    expect(el.querySelectorAll('.pagination__gap')).toHaveLength(2);
  });

  it('carries a "Page 2 of 9" summary for small screens', async () => {
    const { fixture, host, el } = await render();
    host.pageCount.set(9);
    host.page.set(2);
    await fixture.whenStable();
    expect(el.querySelector('.pagination__summary')?.textContent?.trim()).toBe('Page 2 of 9');
  });
});
