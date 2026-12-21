// L2-037 AC7
import { JobTitleGenerator } from './job-title-generator';

describe('JobTitleGenerator', () => {
  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  it('aborts stalled inference and releases its session before returning a bounded excerpt', async () => {
    vi.useFakeTimers();
    const session = { destroy: vi.fn(), prompt: vi.fn(() => new Promise<string>(() => {})) };
    vi.stubGlobal('LanguageModel', { availability: async () => 'available', create: async () => session });
    const generator = new JobTitleGenerator();
    await generator.check();
    const pending = generator.generate('a'.repeat(94) + '🚲'.repeat(100));
    await vi.advanceTimersByTimeAsync(5000);
    expect(await pending).toEqual({ title: 'a'.repeat(94) + '…', source: 'Prompt excerpt' });
    expect(session.destroy).toHaveBeenCalledOnce();
  });

  it('does not start a download when queuing and can recover after a failed setup', async () => {
    const api = { availability: async () => 'downloadable', create: vi.fn().mockRejectedValue(Error()) };
    vi.stubGlobal('LanguageModel', api);
    const generator = new JobTitleGenerator();
    await generator.check();
    expect((await generator.generate('Review logs')).source).toBe('Prompt excerpt');
    expect(api.create).not.toHaveBeenCalled();
    await generator.setup();
    expect(generator.state()).toBe('unavailable');
    await generator.check();
    expect(generator.state()).toBe('downloadable');
  });
});
