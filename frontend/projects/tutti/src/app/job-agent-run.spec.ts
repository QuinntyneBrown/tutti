// Traces to: L2-272 AC1, AC3; L2-273 AC3
import { TestBed } from '@angular/core/testing';
import { jobFacts } from './testing/job-facts';

const NOW = Date.parse('2026-12-24T14:20:00Z');

describe('What the agent reports, on the job page', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(NOW);
  });
  afterEach(() => vi.useRealTimers());

  it('shows the last activity, session, turns and usage of a running job', async () => {
    const facts = await jobFacts({
      status: 'Running',
      startedAt: new Date(NOW - 300_000).toISOString(),
      run: {
        agent: 'claude', structured: true, session: '5b8e7c1a', activeAt: new Date(NOW - 12_000).toISOString(), doing: 'npm test',
        turns: 14, inputTokens: 410_000, outputTokens: 2000, costUsd: 3.184,
      },
    });
    expect(facts).toContain('Last activity: 12 s ago · npm test');
    expect(facts).toContain('Session: 5b8e7c1a');
    expect(facts).toContain('Turns: 14');
    expect(facts).toContain('Usage: 412k tokens · $3.18 reported');
  });

  it('says unavailable, never zero, for what an agent does not report', async () => {
    const facts = await jobFacts({ status: 'Queued', run: { agent: 'agy', activeAt: new Date(NOW).toISOString() } });
    for (const term of ['Session', 'Turns', 'Usage']) expect(facts).toContain(`${term}: Unavailable`);
    expect(facts.some((f) => f.startsWith('Last activity'))).toBe(false);
  });

  it('warns about a silent agent only when Tutti cannot tell whether it hangs', async () => {
    const running = (run: object) => ({ status: 'Running', startedAt: new Date(NOW - 3_600_000).toISOString(), run: { agent: 'agy', activeAt: new Date(NOW - 840_000).toISOString(), ...run } });
    await jobFacts(running({}));
    expect(document.querySelector('.job-detail__quiet')?.textContent?.replace(/\s+/g, ' ').trim()).toMatch(
      /^No output for 14 min\. ?This agent doesn’t report progress, so Tutti won’t stop it\.$/,
    );
    TestBed.resetTestingModule();
    await jobFacts(running({ structured: true }));
    expect(document.querySelector('.job-detail__quiet')).toBeNull();
  });
});
