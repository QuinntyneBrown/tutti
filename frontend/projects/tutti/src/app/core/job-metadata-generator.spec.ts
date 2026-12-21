// L2-037 AC7–10
import { JobMetadataGenerator } from './job-metadata-generator';

describe('JobMetadataGenerator', () => {
  it.each([
    ['Specify permissions', 'spec'], ['Design a page', 'design'], ['Fix the tests', 'implement'],
    ['Test the build', 'test'], ['Review the tests', 'review'], ['Custom task', 'custom'],
  ])('classifies "%s" locally without a model', async (prompt, kind) => {
    vi.stubGlobal('LanguageModel', undefined);
    const generator = new JobMetadataGenerator();
    await generator.check();
    expect(await generator.generate(prompt)).toMatchObject({ kind, source: 'Prompt excerpt + local kind' });
  });

  it.each([
    [{ title: 'Check invoices', kind: 'unknown' }, { title: 'Check invoices', kind: 'review', source: 'Prompt API + local kind' }],
    [{ title: ' ', kind: 'test' }, { title: 'Review invoices', kind: 'test', source: 'Prompt excerpt + Prompt API' }],
  ])('falls back only for invalid fields in %j', async (response, expected) => {
    const session = { destroy: vi.fn(), prompt: async () => JSON.stringify(response) };
    vi.stubGlobal('LanguageModel', { availability: async () => 'available', create: async () => session });
    const generator = new JobMetadataGenerator();
    await generator.check();
    expect(await generator.generate('Review invoices')).toEqual(expected);
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  it('aborts stalled inference and releases its session before returning a bounded excerpt', async () => {
    vi.useFakeTimers();
    const session = { destroy: vi.fn(), prompt: vi.fn(() => new Promise<string>(() => {})) };
    vi.stubGlobal('LanguageModel', { availability: async () => 'available', create: async () => session });
    const generator = new JobMetadataGenerator();
    await generator.check();
    const pending = generator.generate('a'.repeat(94) + '🚲'.repeat(100));
    await vi.advanceTimersByTimeAsync(5000);
    expect(await pending).toEqual({ title: 'a'.repeat(94) + '…', kind: 'implement', source: 'Prompt excerpt + local kind' });
    expect(session.destroy).toHaveBeenCalledOnce();
  });

  it('does not start a download when queuing and can recover after a failed setup', async () => {
    const api = { availability: async () => 'downloadable', create: vi.fn().mockRejectedValue(Error()) };
    vi.stubGlobal('LanguageModel', api);
    const generator = new JobMetadataGenerator();
    await generator.check();
    expect(await generator.generate('Review logs')).toMatchObject({ kind: 'review', source: 'Prompt excerpt + local kind' });
    expect(api.create).not.toHaveBeenCalled();
    await generator.setup();
    expect(generator.state()).toBe('unavailable');
    await generator.check();
    expect(generator.state()).toBe('downloadable');
  });
});
