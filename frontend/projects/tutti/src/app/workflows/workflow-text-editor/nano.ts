export type Availability = 'unavailable' | 'available' | 'downloadable' | 'downloading';
const settings = {
  expectedOutputs: [{ type: 'text', languages: ['en'] }],
  initialPrompts: [
    {
      role: 'system',
      content:
        'Write the requested draft in English. Return only the editable text, without introductory remarks.',
    },
  ],
};
interface Session {
  prompt(instruction: string, options: { signal: AbortSignal }): Promise<string>;
  destroy(): void;
}
interface Model {
  availability(options: typeof settings): Promise<Availability>;
  create(options: typeof settings & { signal: AbortSignal }): Promise<Session>;
}

export class NanoDraft {
  private readonly model = (globalThis as { LanguageModel?: Model }).LanguageModel;
  async availability(): Promise<Availability> {
    try {
      return (await this.model?.availability(settings)) ?? 'unavailable';
    } catch {
      return 'unavailable';
    }
  }

  async request(instruction: string, signal: AbortSignal): Promise<string> {
    if (!this.model) throw new Error('Prompt API unavailable');
    const session = await this.model.create({ ...settings, signal });
    if (signal.aborted) {
      session.destroy();
      signal.throwIfAborted();
    }
    const release = () => session.destroy();
    signal.addEventListener('abort', release, { once: true });
    try {
      return await session.prompt(instruction, { signal });
    } finally {
      if (!signal.aborted) {
        signal.removeEventListener('abort', release);
        release();
      }
    }
  }
}
