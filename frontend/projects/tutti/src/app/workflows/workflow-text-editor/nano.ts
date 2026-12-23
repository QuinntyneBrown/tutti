export type Availability = 'unavailable' | 'available' | 'downloadable' | 'downloading';
const draft =
  'Write the requested draft in English. Return only the editable text, without introductory remarks.';
function settings(content: string) {
  return {
    expectedOutputs: [{ type: 'text', languages: ['en'] }],
    initialPrompts: [{ role: 'system', content }],
  };
}
interface Session {
  prompt(instruction: string, options: { signal: AbortSignal }): Promise<string>;
  destroy(): void;
}
interface Model {
  availability(options: ReturnType<typeof settings>): Promise<Availability>;
  create(options: ReturnType<typeof settings> & { signal: AbortSignal }): Promise<Session>;
}

export class NanoDraft {
  private readonly model = (globalThis as { LanguageModel?: Model }).LanguageModel;
  private readonly options;
  constructor(system = draft) {
    this.options = settings(system);
  }

  async availability(): Promise<Availability> {
    let timer: ReturnType<typeof setTimeout> | undefined;
    try {
      if (!this.model) return 'unavailable';
      const limit = new Promise<Availability>((resolve) => {
        timer = setTimeout(() => resolve('unavailable'), 3000);
      });
      return (await Promise.race([this.model.availability(this.options), limit])) ?? 'unavailable';
    } catch {
      return 'unavailable';
    } finally {
      clearTimeout(timer);
    }
  }

  /** Call from a user gesture. Preparing the model never sends a prompt. */
  async download(signal: AbortSignal): Promise<void> {
    if (!this.model) throw new Error('Prompt API unavailable');
    const session = await this.model.create({ ...this.options, signal });
    session.destroy();
    signal.throwIfAborted();
  }

  async request(instruction: string, signal: AbortSignal): Promise<string> {
    if (!this.model) throw new Error('Prompt API unavailable');
    const session = await this.model.create({ ...this.options, signal });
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
