// Traces to: L2-299 AC1 and AC5, L2-300 AC1
import { job } from '../testing/fixtures';
import { jobDetail, repositoryTile, repositoryTiles, sentences } from './tablet-view';

const NOW = Date.parse('2026-12-27T14:30:00Z');
const NAMES = { self: 'a', names: new Map([['a', 'Desk']]) } as never;

describe('jobDetail', () => {
  it('says why a job waits and when it ended', () => {
    expect(jobDetail(job({ jobId: '1', status: 'Queued' }), NAMES, NOW)).toBe('Waiting for a computer');
    expect(jobDetail(job({ jobId: '1', status: 'Blocked', dependsOn: ['2', '3'] }), NAMES, NOW)).toBe('Waits for 2 jobs');
    expect(jobDetail(job({ jobId: '1', status: 'Cancelled', completedAt: '2026-12-27T14:00:00Z' }), NAMES, NOW)).toMatch(/^Cancelled · Today/);
  });
});

describe('repositoryTiles', () => {
  const of = (url: string, ref = 'main') => job({ jobId: url, repository: { url, ref } });

  it('names each repository once and tells two of the same name apart', () => {
    const tiles = repositoryTiles([of('git@github.com:ada/site.git'), of('https://github.com/kofi/site.git'), of('git@github.com:ada/site.git', 'next'), of('git@github.com:ada/pantry.git')], null);
    expect(tiles.map((tile) => tile.label)).toEqual(['pantry', 'ada/site', 'kofi/site']);
  });

  it('always offers the chosen one, with its branch', () => {
    const chosen = repositoryTile({ url: 'git@github.com:ada/old.git', ref: 'next' });
    const many = Array.from({ length: 9 }, (_, n) => of(`git@github.com:ada/r${n}.git`));
    const tiles = repositoryTiles(many, chosen);
    expect(tiles).toHaveLength(6);
    expect(tiles.find((tile) => tile.key === chosen.key)?.ref).toBe('next');
  });
});

describe('sentences', () => {
  it('leaves out marks and code that nobody wants to hear', () => {
    expect(sentences('# Done\n\n- Fixed **two** tests. See [the log](https://x.test/a).\n```\nrm -rf x\n```\n---\n1. Version 2.4 is out!')).toEqual([
      'Done', 'Fixed two tests.', 'See the log.', 'Version 2.4 is out!',
    ]);
  });
});
