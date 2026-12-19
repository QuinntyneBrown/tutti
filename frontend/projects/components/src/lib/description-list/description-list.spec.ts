import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { DescriptionList } from './description-list';
import { Fact } from '../fact/fact';

@Component({ imports: [DescriptionList, Fact], templateUrl: './description-list.spec.host.html' })
class Host {}

describe('DescriptionList', () => {
  it('pairs each term with its value, mono for machine values, with a narrow variant', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const [facts, narrow] = [...(fixture.nativeElement as HTMLElement).querySelectorAll('dl')];
    expect(facts.classList).toContain('facts');
    expect(facts.classList).not.toContain('facts--narrow');
    expect(narrow.classList).toContain('facts--narrow');

    const terms = [...facts.querySelectorAll('dt.facts__term')].map((t) => t.textContent?.trim());
    expect(terms).toEqual(['Computer', 'Running for', 'Branch']);
    const values = [...facts.querySelectorAll('dd.facts__value')] as HTMLElement[];
    expect(values[0].classList).toContain('facts__value--mono');
    expect(values[0].textContent?.trim()).toBe("Kofi's ThinkPad");
    expect(values[1].classList).not.toContain('facts__value--mono');
    expect(values[1].querySelector('.facts__aside')?.textContent).toBe(' · started 14:07');
    const branch = values[2].querySelector('.facts__branch')!;
    expect(branch.querySelector('tutti-icon')).not.toBeNull();
    expect(branch.textContent?.trim()).toBe('tutti/a9d4-design-csv-export');
  });
});
