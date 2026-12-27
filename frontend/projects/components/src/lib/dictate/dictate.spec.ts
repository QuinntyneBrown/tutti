// Traces to: L2-300 AC2, AC3
import { TestBed } from '@angular/core/testing';
import { Dictate } from './dictate';

class FakeRecognition {
  static all: FakeRecognition[] = [];
  onresult?: (event: unknown) => void;
  onerror?: (event: { error: string }) => void;
  onend?: () => void;
  aborted = false;
  constructor() {
    FakeRecognition.all.push(this);
  }
  start() {}
  stop() {
    this.onend?.();
  }
  abort() {
    this.aborted = true;
  }
  hear(...parts: string[]) {
    this.onresult?.({ results: parts.map((transcript) => [{ transcript }]) });
  }
}
const speech = window as unknown as { SpeechRecognition?: unknown };
const last = () => FakeRecognition.all.at(-1)!;

async function render() {
  const fixture = TestBed.createComponent(Dictate);
  const said: string[] = [];
  fixture.componentInstance.said.subscribe((text) => said.push(text));
  await fixture.whenStable();
  const host = fixture.nativeElement as HTMLElement;
  const tap = async () => {
    host.querySelector('button')!.click();
    await fixture.whenStable();
  };
  return { fixture, host, said, tap };
}

describe('Dictate', () => {
  beforeEach(() => {
    FakeRecognition.all = [];
    speech.SpeechRecognition = FakeRecognition;
  });
  afterEach(() => delete speech.SpeechRecognition);

  it('goes on across sentences until Stop', async () => {
    const { host, said, tap } = await render();
    expect(host.textContent).toContain('may send the audio');
    await tap();
    expect(host.textContent).toContain('Listening');
    last().hear('add a dark');
    last().hear('add a dark theme');
    last().onend!();
    last().hear('and test it');
    expect(said.at(-1)).toBe('add a dark theme and test it');
    // Silence between sentences is not a problem.
    last().onerror!({ error: 'no-speech' });
    last().onend!();
    expect(FakeRecognition.all).toHaveLength(3);
    await tap();
    expect(FakeRecognition.all).toHaveLength(3);
    expect(host.querySelector('button')!.textContent).toContain('Speak');
  });

  it('says what to do when the microphone is blocked or nothing is heard', async () => {
    const { fixture, host, tap } = await render();
    await tap();
    last().onerror!({ error: 'not-allowed' });
    await fixture.whenStable();
    expect(host.querySelector('[role=alert]')!.textContent).toContain('microphone is blocked');
    await tap();
    last().onend!();
    await fixture.whenStable();
    expect(host.querySelector('[role=alert]')!.textContent).toContain('Nothing was heard');
  });

  it('stops listening when it goes away', async () => {
    const { fixture, said, tap } = await render();
    await tap();
    const session = last();
    fixture.destroy();
    session.hear('private');
    expect(session.aborted).toBe(true);
    expect(said).toEqual([]);
  });

  it('draws nothing without speech input', async () => {
    delete speech.SpeechRecognition;
    const { host } = await render();
    expect(host.querySelector('button')).toBeNull();
    expect(host.textContent?.trim()).toBe('');
  });
});
