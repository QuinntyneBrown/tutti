import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, booleanAttribute, inject, input, output, signal } from '@angular/core';
import { Button } from '../button/button';
import { Icon } from '../icon/icon';

// The Web Speech API isn't in every browser, nor in the DOM typings.
interface Recognition {
  lang: string;
  interimResults: boolean;
  onresult: ((event: { results: ArrayLike<ArrayLike<{ transcript: string }> & { isFinal: boolean }> }) => void) | null;
  onerror: ((event: { error: string }) => void) | null;
  onend: (() => void) | null;
  start(): void;
  stop(): void;
  abort(): void;
}
type RecognitionType = new () => Recognition;

const PROBLEMS: Record<string, string> = {
  'not-allowed': 'The microphone is blocked. Allow it for this page in your browser, or type instead.',
  'service-not-allowed': 'This browser doesn’t allow speech input here. Type instead.',
  'audio-capture': 'No microphone was found. Connect one, or type instead.',
  network: 'The browser’s speech service can’t be reached. Try again, or type instead.',
  silent: 'Nothing was heard. Choose Speak and try again.',
};

/**
 * Speak instead of typing (MP Tablet mode, L2-300). It listens until Stop, across pauses, and emits
 * everything said so far each time it hears more. It draws nothing where the browser has no speech input.
 */
@Component({
  selector: 'tutti-dictate',
  templateUrl: './dictate.html',
  styleUrl: './dictate.scss',
  imports: [Button, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Dictate {
  private readonly window = inject(DOCUMENT).defaultView as
    | (Window & { SpeechRecognition?: RecognitionType; webkitSpeechRecognition?: RecognitionType })
    | null;
  private readonly type = this.window?.SpeechRecognition ?? this.window?.webkitSpeechRecognition;
  private recognition?: Recognition;
  private before = '';
  private heard = '';

  readonly disabled = input(false, { transform: booleanAttribute });
  /** Listening began: remember the text to add to. */
  readonly started = output<void>();
  /** Everything said since it began. */
  readonly said = output<string>();
  readonly listening = signal(false);
  readonly supported = !!this.type;
  protected readonly problem = signal('');

  constructor() {
    inject(DestroyRef).onDestroy(() => this.end(true));
  }

  toggle(): void {
    if (this.listening()) this.stop();
    else this.start();
  }

  /** Ends listening. What was said stays. */
  stop(): void {
    this.end(false);
  }

  private start(): void {
    this.problem.set('');
    this.before = '';
    this.heard = '';
    this.started.emit();
    this.listening.set(true);
    this.listen();
  }

  private listen(): void {
    const recognition = new this.type!();
    this.recognition = recognition;
    recognition.lang = this.window!.navigator.language;
    recognition.interimResults = true;
    recognition.onresult = (event) => {
      if (this.recognition !== recognition) return;
      const parts = Array.from({ length: event.results.length }, (_, i) => event.results[i][0].transcript.trim());
      this.heard = parts.filter(Boolean).join(' ');
      this.said.emit(join(this.before, this.heard));
    };
    recognition.onerror = ({ error }) => {
      if (this.recognition !== recognition || error === 'aborted') return;
      // Silence after some words is a pause for breath, not a problem.
      if (error === 'no-speech' && (this.before || this.heard)) return;
      this.fail(error === 'no-speech' ? 'silent' : error);
    };
    // The browser ends after each sentence: go on until the owner chooses Stop.
    recognition.onend = () => {
      if (this.recognition !== recognition || !this.listening()) return;
      if (!this.heard && !this.before) return this.fail('silent');
      this.before = join(this.before, this.heard);
      this.heard = '';
      this.listen();
    };
    try {
      recognition.start();
    } catch {
      this.fail('service-not-allowed');
    }
  }

  private fail(error: string): void {
    this.problem.set(PROBLEMS[error] ?? 'Speech input stopped. Try again, or type instead.');
    this.end(true);
  }

  private end(abort: boolean): void {
    const recognition = this.recognition;
    this.listening.set(false);
    if (abort) {
      // Late results of an aborted session are nobody's words.
      this.recognition = undefined;
      recognition?.abort();
    } else recognition?.stop();
  }
}

function join(a: string, b: string): string {
  return [a, b].filter(Boolean).join(' ');
}
