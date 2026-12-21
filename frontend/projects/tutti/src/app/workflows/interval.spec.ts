// L2-092 AC2. Only fixed durations can be scheduled.
import { JobMetadataGenerator } from '../core/job-metadata-generator';
import { duration, resolveInterval } from './interval';

describe('workflow intervals', () => {
  afterEach(() => vi.unstubAllGlobals());
  it.each([
    ['every half hour', 1800],
    ['every 15 minutes', 900],
    ['1h 30m', 5400],
    ['an hour', 3600],
    ['every other day', 172800],
    ['3 days and 1 hour', 262800],
    ['twice a day', 43200],
    ['daily', 86400],
    ['weekly', 604800],
    ['1.5 hours', 5400],
    ['every five minutes', 300],
    ['60s', 60],
    ['365 days', 31536000],
  ] as const)('falls back locally for %s', async (text, seconds) => {
    vi.stubGlobal('LanguageModel', undefined);
    const model = new JobMetadataGenerator();
    await model.check();
    expect(await resolveInterval(text, model)).toEqual({ seconds, source: 'Local fallback' });
  });
  it.each([
    '',
    '1',
    'soon',
    'some time',
    '30 seconds',
    '-3m',
    '2 min 7',
    '366 days',
    '8am',
    'every Tuesday',
    '1 month',
    'every 5 to 10 minutes',
  ])('refuses %s offline', async (text) => {
    vi.stubGlobal('LanguageModel', undefined);
    expect(await resolveInterval(text, new JobMetadataGenerator())).toBeUndefined();
  });
  it('uses the browser for natural language and ignores bad, conflicting and calendar responses', async () => {
    const prompt = vi
      .fn()
      .mockResolvedValueOnce('{"seconds":7200}')
      .mockResolvedValueOnce('bad json')
      .mockResolvedValue('{"seconds":90}');
    const session = { destroy: vi.fn(), prompt };
    vi.stubGlobal('LanguageModel', {
      availability: async () => 'available',
      create: async () => session,
    });
    const model = new JobMetadataGenerator();
    await model.check();
    expect(await resolveInterval('a couple of hours', model)).toEqual({
      seconds: 7200,
      source: 'Prompt API',
    });
    expect(prompt.mock.calls[0][1].responseConstraint.required).toEqual(['seconds']);
    expect(await resolveInterval('1 day', model)).toEqual({
      seconds: 86400,
      source: 'Local fallback',
    });
    expect(await resolveInterval('every 2 hours', model)).toEqual({
      seconds: 7200,
      source: 'Local fallback',
    });
    expect(await resolveInterval('every Monday at 10', model)).toBeUndefined();
    expect(await resolveInterval('40 seconds', model)).toBeUndefined();
    expect(await resolveInterval('5-10 minutes', model)).toBeUndefined();
  });
  it('formats the complete duration, even with seconds', () => {
    expect(duration(1800)).toBe('30 minutes');
    expect(duration(90061)).toBe('1 day 1 hour 1 minute 1 second');
  });
});
