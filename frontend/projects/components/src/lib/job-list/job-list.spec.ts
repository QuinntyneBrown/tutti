// Traces to: L2-036 (the jobs board), L2-063 AC1, L2-068, L2-069, L2-074 (the callback follow-up)
import { TestBed } from '@angular/core/testing';
import { JobList, JobRow } from './job-list';

const JOBS: JobRow[] = [
  {
    id: 'a1', kind: 'test', title: 'Acceptance tests for CSV invoice export', priority: 'normal', source: 'ledger-api@main',
    note: 'Waits for: Implement CSV invoice export endpoint', computer: null, status: 'Blocked', hasDependencies: true,
    time: 'blocked', timeTone: 'quiet',
  },
  {
    id: 'b2', kind: 'implement', title: 'Add rate limiting to /api/payments', priority: 'high', source: 'ledger-api@main',
    computer: "Ada's MacBook Pro", status: 'Running', time: '4:12',
  },
  {
    id: 'c3', kind: 'test', title: 'Fix flaky test', priority: 'low', source: 'ledger-api@main', note: 'exit code 1',
    noteTone: 'failed', computer: "Kofi's ThinkPad", status: 'Failed', time: '13:58', timeTone: 'failed',
  },
];

async function render(focusComputer: string | null = null) {
  const fixture = TestBed.createComponent(JobList);
  fixture.componentRef.setInput('jobs', JOBS);
  fixture.componentRef.setInput('focusComputer', focusComputer);
  await fixture.whenStable();
  const root = fixture.nativeElement as HTMLElement;
  const items = [...root.querySelectorAll('ul.job-list > li.job-list__item')] as HTMLElement[];
  return { fixture, root, items };
}

const FROM_CLIENTS: JobRow[] = [
  { ...JOBS[1], id: 'd4', sender: { name: 'Invoice bot', kind: 'cli' } },
  { ...JOBS[1], id: 'e5', sender: { name: 'Phone app', kind: 'web' } },
];

describe('JobList', () => {
  // L2-063 AC1: a client's job shows its icon and name before the repository; the name reads "From …" to screen readers.
  it('shows who sent a job before its source: a terminal for a command line, a window for a web app', async () => {
    const fixture = TestBed.createComponent(JobList);
    fixture.componentRef.setInput('jobs', [...FROM_CLIENTS, JOBS[0]]);
    await fixture.whenStable();
    const [cli, web, ui] = [...(fixture.nativeElement as HTMLElement).querySelectorAll('.job-list__sub')] as HTMLElement[];

    expect(cli.textContent?.replace(/\s+/g, ' ').trim()).toBe('From Invoice bot · ledger-api@main');
    expect(cli.querySelector('.job-list__sender-icon svg')).toBeTruthy();
    expect(cli.querySelector('.job-list__sender-icon')?.getAttribute('data-icon')).toBe('terminal');
    expect(cli.querySelector('.job-list__sender .visually-hidden')?.textContent).toBe('From ');
    expect(cli.querySelector('.job-list__sender-sep')?.getAttribute('aria-hidden')).toBe('true');
    expect(web.querySelector('.job-list__sender-icon')?.getAttribute('data-icon')).toBe('app-window');
    expect(web.querySelector('.job-list__sender-name')?.textContent).toBe('Phone app');
    expect(ui.querySelector('.job-list__sender')).toBeNull();
  });

  // L2-068 AC7 (MP JobRow intake): a job whose key arrived twice reads "sent 2×" after its title and priority.
  it('says when one key sent a job more than once', async () => {
    const fixture = TestBed.createComponent(JobList);
    fixture.componentRef.setInput('jobs', [{ ...JOBS[1], id: 's2', sentTimes: 2 }, { ...JOBS[1], id: 's1', sentTimes: 1 }, JOBS[0]]);
    await fixture.whenStable();
    const [twice, once, none] = [...(fixture.nativeElement as HTMLElement).querySelectorAll('.job-list__title-line')] as HTMLElement[];

    const tag = twice.querySelector('.job-list__sent')!;
    expect(tag.textContent).toBe('sent 2× with one key, kept as one job');
    expect(tag.querySelector('.visually-hidden')?.textContent).toBe(' with one key, kept as one job');
    expect(tag.getAttribute('title')).toBe('Sent 2 times with one key; kept as one job');
    expect(twice.lastElementChild).toBe(tag);
    expect(once.querySelector('.job-list__sent')).toBeNull();
    expect(none.querySelector('.job-list__sent')).toBeNull();
  });

  // L2-069 (MP JobRow stuck): the note of a job no computer can take is in the warning colour.
  it('sets a warning note apart from a failed one', async () => {
    const fixture = TestBed.createComponent(JobList);
    fixture.componentRef.setInput('jobs', [
      { ...JOBS[1], id: 'w1', note: 'No computer can take this job', noteTone: 'warning' },
      { ...JOBS[1], id: 'f1', note: 'exit code 1', noteTone: 'failed' },
    ]);
    await fixture.whenStable();
    const [warning, failed] = [...(fixture.nativeElement as HTMLElement).querySelectorAll('.job-list__sub > span:last-child')] as HTMLElement[];
    expect(warning.className).toBe('job-list__note--warning');
    expect(warning.textContent).toBe(' · No computer can take this job');
    expect(failed.className).toBe('job-list__note--failed');
  });

  // L2-074 (MP JobRow followUp): the callback's trouble after the note, retrying in the warning colour, failed in Signal ink.
  it('follows the note with the callback, in its own tone', async () => {
    const fixture = TestBed.createComponent(JobList);
    fixture.componentRef.setInput('jobs', [
      { ...JOBS[1], id: 'r1', note: undefined, followUp: 'callback retrying', followUpTone: 'warning' },
      { ...JOBS[1], id: 'f1', note: 'exit code 1', noteTone: 'failed', followUp: 'callback failed', followUpTone: 'failed' },
    ]);
    await fixture.whenStable();
    const [retrying, failed] = [...(fixture.nativeElement as HTMLElement).querySelectorAll('.job-list__sub')] as HTMLElement[];
    const retry = retrying.querySelector('.job-list__follow-up')!;
    expect(retry.textContent).toBe(' · callback retrying');
    expect(retry.classList).toContain('job-list__follow-up--warning');
    expect(failed.textContent).toContain(' · exit code 1 · callback failed');
    expect(failed.querySelector('.job-list__follow-up')!.classList).toContain('job-list__follow-up--failed');
  });

  it('has decorative column heads and a list labelled "Jobs"', async () => {
    const { root, items } = await render();
    const heads = root.querySelector('.job-list__columns')!;
    expect(heads.getAttribute('aria-hidden')).toBe('true');
    expect([...heads.children].map((c) => c.textContent?.trim())).toEqual(['Kind', 'Job', 'Computer', 'Status', 'Time']);
    expect(heads.children[3].getAttribute('title')).toBe('Blocked · Queued · Running · Done');
    expect(root.querySelector('ul.job-list')?.getAttribute('aria-label')).toBe('Jobs');
    expect(items.length).toBe(3);
  });

  it('shows kind, title, priority, source and note, computer, status track and time in one row button', async () => {
    const { items } = await render();
    const [blocked, running, failed] = items;
    const row = running.querySelector('button.job-list__row') as HTMLButtonElement;
    expect(row.type).toBe('button');
    expect(row.querySelector('tutti-kind-tag')?.textContent?.trim()).toBe('implement');
    expect(row.querySelector('.job-list__title')?.textContent?.trim()).toBe('Add rate limiting to /api/payments');
    expect(row.querySelector('tutti-priority-tag')?.classList).toContain('priority-tag--high');
    expect(row.querySelector('.job-list__sub')?.textContent?.trim()).toBe('ledger-api@main');
    expect(row.querySelector('.job-list__computer bdi')?.textContent).toBe("Ada's MacBook Pro");
    expect(row.querySelector('.job-list__track tutti-status-track')?.getAttribute('aria-label')).toBe('Status: Running');
    expect(row.querySelector('.job-list__time')?.textContent?.trim()).toBe('4:12');

    expect(blocked.querySelector('.job-list__sub')?.textContent?.trim()).toBe(
      'ledger-api@main · Waits for: Implement CSV invoice export endpoint',
    );
    const none = blocked.querySelector('.job-list__computer')!;
    expect(none.classList).toContain('job-list__computer--none');
    expect(none.textContent?.trim()).toBe('not claimed');
    expect(blocked.querySelector('.job-list__time')?.classList).toContain('job-list__time--quiet');
    expect(blocked.querySelector('.status-track__segment')?.classList).toContain('status-track__segment--blocked');

    expect(failed.querySelector('.job-list__note--failed')?.textContent).toBe(' · exit code 1');
    expect(failed.querySelector('.job-list__time')?.classList).toContain('job-list__time--failed');
  });

  it('emits the job when its row is chosen', async () => {
    const { fixture, items } = await render();
    const chosen: string[] = [];
    fixture.componentInstance.jobSelect.subscribe((job) => chosen.push(job.id));
    (items[2].querySelector('.job-list__row') as HTMLButtonElement).click();
    expect(chosen).toEqual(['c3']);
  });

  it('dims the jobs of other computers while one computer is in focus', async () => {
    const { items } = await render("Ada's MacBook Pro");
    expect(items.map((i) => i.classList.contains('job-list__item--dim'))).toEqual([true, false, true]);
  });

  // The jobs list API has no repository yet: a row without a source shows the note alone.
  it('leaves out the " · " before the note when there is no source', async () => {
    const fixture = TestBed.createComponent(JobList);
    fixture.componentRef.setInput('jobs', [{ ...JOBS[0], source: '' }]);
    await fixture.whenStable();
    const sub = (fixture.nativeElement as HTMLElement).querySelector('.job-list__sub')!;
    expect(sub.textContent).toBe('Waits for: Implement CSV invoice export endpoint');
  });

  // L2-052 AC2: past `virtualFrom` rows only the rows in view are in the DOM.
  it('virtualizes long lists and keeps short ones whole', async () => {
    const many = Array.from({ length: 1000 }, (_, i) => ({ ...JOBS[1], id: `j${i}`, title: `Job ${i}` }));
    const fixture = TestBed.createComponent(JobList);
    fixture.componentRef.setInput('jobs', many);
    await fixture.whenStable();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('cdk-virtual-scroll-viewport.job-list__viewport')).not.toBeNull();
    expect(root.querySelectorAll('li.job-list__item').length).toBeLessThan(100);
    expect(root.querySelector('ul.job-list')?.getAttribute('aria-label')).toBe('Jobs');

    fixture.componentRef.setInput('jobs', many.slice(0, 100));
    await fixture.whenStable();
    expect(root.querySelector('cdk-virtual-scroll-viewport')).toBeNull();
    expect(root.querySelectorAll('li.job-list__item').length).toBe(100);
  });
});
