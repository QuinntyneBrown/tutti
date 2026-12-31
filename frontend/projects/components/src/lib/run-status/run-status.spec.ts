// Traces to: L2-293, L2-325
import { TestBed } from '@angular/core/testing';
import { RunStatus } from './run-status';

async function render(status: string) {
  const fixture = TestBed.createComponent(RunStatus);
  fixture.componentRef.setInput('status', status);
  await fixture.whenStable();
  return fixture.nativeElement as HTMLElement;
}

describe('RunStatus', () => {
  it('says each status in words with its own icon', async () => {
    const icons = new Set<string>();
    const all = ['Blocked', 'Queued', 'Running', 'Paused', 'Needs review', 'Succeeded', 'Completed with gaps', 'Failed', 'Cancelled'];
    for (const status of all) {
      const host = await render(status);
      expect(host.textContent?.trim()).toBe(all.indexOf(status) < 5 ? 'Working' : 'Done');
      icons.add(host.querySelector('svg')!.innerHTML);
    }
    expect(icons.size).toBe(all.length);
  });

  it('tones by modifier and shows an unknown status as a word', async () => {
    expect((await render('Completed with gaps')).classList).toContain('run-status--completed-with-gaps');
    const unknown = await render('Archived');
    expect(unknown.textContent?.trim()).toBe('Working');
    expect(unknown.querySelector('svg')).toBeNull();
  });
});
