// Traces to: L2-270 AC2
import { jobFacts } from './testing/job-facts';

const NOW = Date.parse('2026-12-24T14:20:00Z');

describe('Attempts on the job page', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(NOW);
  });
  afterEach(() => vi.useRealTimers());

  it('counts down to the next attempt and says how the last one ended', async () => {
    const facts = await jobFacts({
      notBefore: new Date(NOW + 100_000).toISOString(),
      lastAttempt: { cause: 'agent-error', exitCode: 1 },
    });
    expect(facts.find((f) => f.startsWith('Next attempt'))).toMatch(/^Next attempt: 2 of 3 · in 1 min 40 s$/);
    expect(facts.find((f) => f.startsWith('Last attempt'))).toMatch(/^Last attempt: Agent error · exit code 1$/);
  });

  it('shows the attempt without a wait once it is due', async () => {
    const facts = await jobFacts({ notBefore: new Date(NOW - 1000).toISOString() });
    expect(facts.find((f) => f.startsWith('Attempt'))).toMatch(/^Attempt: 2 of 3$/);
    expect(facts.some((f) => f.startsWith('Last attempt'))).toBe(false);
  });
});
