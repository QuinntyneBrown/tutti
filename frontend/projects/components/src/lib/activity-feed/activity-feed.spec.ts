import { TestBed } from '@angular/core/testing';
import { ActivityFeed, ActivityItem } from './activity-feed';

const ITEMS: ActivityItem[] = [
  { id: 'a', time: '14:19:46', tone: 'claim', who: "Mira's Mac mini", text: 'started Review PR #214' },
  { id: 'b', time: '14:17:00', tone: 'neutral', who: "Ada's MacBook Pro", text: 'queued Fix flaky test' },
  { id: 'c', time: '14:07:10', tone: 'pass', who: 'Design CSV invoice export', text: "succeeded on Mira's Mac mini · 17m 02s" },
];

describe('ActivityFeed', () => {
  it('is an ordered list labelled "Recent activity" with time, tone dot, who and what', async () => {
    const fixture = TestBed.createComponent(ActivityFeed);
    fixture.componentRef.setInput('items', ITEMS);
    await fixture.whenStable();
    const list = (fixture.nativeElement as HTMLElement).querySelector('ol')!;
    expect(list.classList).toContain('activity-feed');
    expect(list.getAttribute('aria-label')).toBe('Recent activity');
    const items = list.querySelectorAll('li.activity-feed__item');
    expect(items.length).toBe(3);
    const first = items[0];
    expect(first.querySelector('.activity-feed__time')?.textContent).toBe('14:19:46');
    const dot = first.querySelector('.activity-feed__dot')!;
    expect(dot.classList).toContain('activity-feed__dot--claim');
    expect(dot.getAttribute('aria-hidden')).toBe('true');
    expect(first.querySelector('.activity-feed__text .activity-feed__who')?.textContent).toBe("Mira's Mac mini");
    expect(first.querySelector('.activity-feed__text')?.textContent?.replace(/\s+/g, ' ').trim()).toBe(
      "Mira's Mac mini started Review PR #214",
    );
    expect(items[1].querySelector('.activity-feed__dot')?.className).toBe('activity-feed__dot');
  });

  it('takes another label', async () => {
    const fixture = TestBed.createComponent(ActivityFeed);
    fixture.componentRef.setInput('items', []);
    fixture.componentRef.setInput('label', 'Activity');
    await fixture.whenStable();
    expect((fixture.nativeElement as HTMLElement).querySelector('ol')?.getAttribute('aria-label')).toBe('Activity');
  });
});
