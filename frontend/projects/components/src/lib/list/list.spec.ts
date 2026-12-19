import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { List } from './list';
import { ListItem } from '../list-item/list-item';

@Component({ imports: [List, ListItem], templateUrl: './list.spec.host.html' })
class Host {}

describe('List', () => {
  it('is a list of rows, each with a title, meta and projected lead and trail', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const list = (fixture.nativeElement as HTMLElement).querySelector('ul')!;
    expect(list.classList).toContain('list');
    const [first, second] = [...list.querySelectorAll('.list__item')] as HTMLElement[];
    expect(first.tagName).toBe('LI');
    expect(first.querySelector('.list__body .list__title')?.textContent?.trim()).toBe('Ada’s MacBook Pro');
    expect(first.querySelector('.list__body .list__meta')?.textContent?.trim()).toBe('macOS 15 · 2 slots');
    expect(first.firstElementChild?.textContent).toBe('AM');
    expect(first.lastElementChild?.textContent).toBe('Busy');
    expect(first.classList).not.toContain('list__item--interactive');

    expect(second.tagName).toBe('A');
    expect(second.classList).toContain('list__item--interactive');
    const meta = second.querySelector('.list__meta')!;
    expect(meta.getAttribute('title')).toBe('Last seen 2 hours ago on the office network');
  });
});
