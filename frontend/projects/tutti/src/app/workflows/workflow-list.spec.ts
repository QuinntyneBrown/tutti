// Traces to: L2-293, L2-294, L2-295
import { byLastRun, inFilter, matches, named, progress, relativeDay, runRows, scheduleRows, sorted, span } from './workflow-list';

const run = (id: string, title: string, status: string, day: number, more = {}) => ({
  id, title, status, count: 1, createdAt: `2026-12-${day}T12:00:00Z`, ...more,
});

describe('workflow list', () => {
  it('reads the project from a title and drops leading Markdown', () => {
    expect(named('Harbour · Visual research')).toEqual({ project: 'Harbour', name: 'Visual research' });
    expect(named('Harbour · Art · Night')).toEqual({ project: 'Harbour', name: 'Art · Night' });
    expect(named('# Goal\n\nKeep it true')).toEqual({ project: '', name: 'Goal' });
    expect(named('> - **Check** `main`')).toEqual({ project: '', name: 'Check main' });
    expect(named('#')).toEqual({ project: '', name: '#' });
    expect(named('Fix #42')).toEqual({ project: '', name: 'Fix #42' });
  });

  it('asks for the owner on pauses, reviews and only the newest failure', () => {
    const rows = runRows([
      run('new', 'A', 'Succeeded', 22), run('old', 'A', 'Failed', 21), run('b', 'B', 'Failed', 20),
      run('c', 'C', 'Paused', 10), run('c2', 'C', 'Succeeded', 11), run('d', 'D', 'Running', 9, { hasPauses: true }),
    ]);
    expect(rows.filter((r) => r.needsYou).map((r) => r.id)).toEqual(['b', 'c', 'd']);
    expect(rows.filter((r) => inFilter(r, 'needs')).length).toBe(3);
    expect(rows.filter((r) => inFilter(r, 'running')).map((r) => r.id)).toEqual(['c', 'd']);
  });

  it('leaves a dismissed failure out, but not a pause of the same run', () => {
    const rows = runRows([
      run('a', 'A', 'Failed', 22, { dismissed: true }), run('b', 'B', 'Failed', 22, { dismissed: true, hasPauses: true }),
    ]);
    expect(rows.map((r) => r.needsYou)).toEqual([false, true]);
  });

  it('puts the templates used last first', () => {
    const template = (id: string, name: string, day?: number) => ({
      id, name, project: '', title: name, count: 1, revision: 1,
      ...(day && { lastRun: { id: 'r', status: 'Succeeded', createdAt: `2026-12-${day}T12:00:00Z` } }),
    });
    expect(byLastRun([template('1', 'B'), template('2', 'A'), template('3', 'C', 20), template('4', 'D', 21)]).map((t) => t.id))
      .toEqual(['4', '3', '2', '1']);
  });

  it('tells workflows apart by template, and by title without one', () => {
    const rows = runRows([
      run('renamed', 'A new', 'Succeeded', 22, { templateId: 't' }), run('old', 'A', 'Failed', 21, { templateId: 't' }),
      run('other', 'A', 'Failed', 20),
    ]);
    expect(rows.filter((r) => r.needsYou).map((r) => r.id)).toEqual(['other']);
  });

  it('says how long, how far and why', () => {
    expect([null, 0, 59_999, 3_599_000, 8_400_000, 273_600_000].map(span)).toEqual(['—', '0 s', '59 s', '59 min', '2 h 20 min', '3 d 4 h']);
    const [row] = runRows([run('a', 'A', 'Needs review', 20, { hasPendingWork: true, ended: 0, step: 'Plan' })], Date.parse('2026-12-20T12:05:00Z'));
    expect([row.why, row.took, progress(row)]).toEqual(['Tasks to check from “Plan”', 300_000, '0 of 1 job']);
    expect(progress({ ...row, cancelling: 1 })).toBe('0 of 1 job · 1 cancelling');
    const [blockedOne, blockedMany] = runRows([
      run('b1', 'Deploy', 'Blocked', 20, { hasPendingWork: true, ended: 0, step: 'Staging release' }),
      run('b2', 'Announce', 'Blocked', 20, { hasPendingWork: true, ended: 0, step: 'Staging release', cause: '1 job' }),
    ]);
    expect(blockedOne.why).toBe('Waiting for “Staging release”');
    expect(blockedMany.why).toBe('Waiting for “Staging release” and 1 job');
    expect(inFilter(blockedOne, 'running')).toBe(true);
    expect(blockedOne.needsYou).toBe(false);
  });

  it('matches every word in the name or project', () => {
    const row = { name: 'Visual research', project: 'Harbour' };
    expect(matches(row, ' harb  VISUAL', '')).toBe(true);
    expect(matches(row, 'harbour gallery', '')).toBe(false);
    expect(matches(row, '', 'Platform')).toBe(false);
  });

  it('merges loops and scheduled workflows, without jobs or stopped loops', () => {
    const loop = { id: 'l', title: 'Check', lastRunId: 'r', seconds: 1800, nextAt: '2026-12-28T00:00:00Z', stopped: false };
    const rows = scheduleRows([loop, { ...loop, id: 'gone', stopped: true }], [
      { id: 's', kind: 'workflow', title: 'Once only', nextAt: '2026-12-29T00:00:00Z' },
      { id: 'j', kind: 'job', title: 'Job', nextAt: '2026-12-29T00:00:00Z' },
    ]);
    expect(rows.map((r) => [r.id, r.every, r.loop])).toEqual([['l', 'Every 30 minutes', true], ['s', 'Once', false]]);
  });

  it('sorts text and numbers both ways without changing the list', () => {
    const rows = [{ n: 'Check 10' }, { n: 'Check 9' }];
    expect(sorted(rows, { key: 'n', direction: 'asc' }, (r) => r.n).map((r) => r.n)).toEqual(['Check 9', 'Check 10']);
    expect(rows[0].n).toBe('Check 10');
  });

  it('names days near today, across a new year too', () => {
    const now = new Date(2027, 0, 1, 0, 30);
    expect(relativeDay(new Date(2027, 0, 1, 0, 5).toISOString(), now)).toMatch(/^Today, /);
    expect(relativeDay(new Date(2026, 11, 31, 23, 59).toISOString(), now)).toMatch(/^Yesterday, /);
    expect(relativeDay(new Date(2027, 0, 2, 9).toISOString(), now)).toMatch(/^Tomorrow, /);
    expect(relativeDay(new Date(2026, 11, 24, 9).toISOString(), now)).toContain('2026');
  });
});
