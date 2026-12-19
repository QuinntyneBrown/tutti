import { TestBed } from '@angular/core/testing';
import { PriorityTag, Priority } from './priority-tag';

async function render(priority: Priority) {
  const fixture = TestBed.createComponent(PriorityTag);
  fixture.componentRef.setInput('priority', priority);
  await fixture.whenStable();
  return fixture.nativeElement as HTMLElement;
}

describe('PriorityTag', () => {
  it('shows High with its modifier and reads "High priority"', async () => {
    const host = await render('high');
    expect(host.classList).toContain('priority-tag');
    expect(host.classList).toContain('priority-tag--high');
    expect(host.textContent?.replace(/\s+/g, ' ').trim()).toBe('High priority');
    expect(host.querySelector('.visually-hidden')?.textContent).toBe(' priority');
  });

  it('shows Low with its modifier', async () => {
    const host = await render('low');
    expect(host.classList).toContain('priority-tag--low');
    expect(host.textContent).toContain('Low');
  });

  it('shows nothing for normal priority', async () => {
    const host = await render('normal');
    expect(host.classList).not.toContain('priority-tag');
    expect(host.hidden).toBe(true);
    expect(host.textContent?.trim()).toBe('');
  });
});
