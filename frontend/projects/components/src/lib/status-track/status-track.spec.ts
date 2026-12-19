import { TestBed } from '@angular/core/testing';
import { StatusTrack } from './status-track';
import type { JobStatus } from '../status-label/status-label';

async function segments(status: JobStatus, hasDependencies = false) {
  const fixture = TestBed.createComponent(StatusTrack);
  fixture.componentRef.setInput('status', status);
  fixture.componentRef.setInput('hasDependencies', hasDependencies);
  await fixture.whenStable();
  const host = fixture.nativeElement as HTMLElement;
  const cells = [...host.querySelectorAll('.status-track__segment')].map((s) =>
    [...s.classList].filter((c) => c.startsWith('status-track__segment--')).map((c) => c.slice(23)).join(' '),
  );
  return { host, cells };
}

describe('StatusTrack', () => {
  it('is an image named by the status, with four segments', async () => {
    const { host, cells } = await segments('Running');
    expect(host.classList).toContain('status-track');
    expect(host.getAttribute('role')).toBe('img');
    expect(host.getAttribute('aria-label')).toBe('Status: Running');
    expect(cells.length).toBe(4);
  });

  it('skips Blocked for a job with no dependencies', async () => {
    expect((await segments('Queued')).cells).toEqual(['skipped', 'queued', '', '']);
    expect((await segments('Running')).cells).toEqual(['skipped', 'past', 'running', '']);
  });

  it('fills past segments when the job had dependencies', async () => {
    expect((await segments('Blocked', true)).cells).toEqual(['blocked', '', '', '']);
    expect((await segments('Queued', true)).cells).toEqual(['past', 'queued', '', '']);
    expect((await segments('Running', true)).cells).toEqual(['past', 'past', 'running', '']);
  });

  it('a blocked job is never skipped, even without dependencies listed', async () => {
    expect((await segments('Blocked')).cells).toEqual(['blocked', '', '', '']);
  });

  it('tones Done by result', async () => {
    expect((await segments('Succeeded')).cells).toEqual(['skipped', 'past', 'past', 'succeeded']);
    expect((await segments('Failed', true)).cells).toEqual(['past', 'past', 'past', 'failed']);
    expect((await segments('Cancelled')).cells).toEqual(['skipped', 'past', 'past', 'cancelled']);
  });
});
