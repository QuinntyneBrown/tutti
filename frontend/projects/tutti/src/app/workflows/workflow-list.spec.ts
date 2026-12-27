// Traces to: L2-293
import { inFilter, matches, named, relativeDay, runRows, scheduleRows, sorted } from './workflow-list';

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
    expect(rows.filter((r) => inFilter(r, 'running')).map((r) => r.id)).toEqual(['d']);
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
