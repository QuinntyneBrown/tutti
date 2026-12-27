import { DOCUMENT, Injectable, inject, signal } from '@angular/core';
import { sentences } from './tablet-view';

/** Reads a text aloud with a voice of this device (L2-299 AC5), where the browser can speak. */
@Injectable({ providedIn: 'root' })
export class ReadAloud {
  private readonly document = inject(DOCUMENT);
  private readonly speech = this.document.defaultView?.speechSynthesis;
  readonly supported = !!this.speech;
  readonly reading = signal(false);
  private version = 0;

  start(text: string): void {
    const { speech } = this;
    const parts = sentences(text);
    if (!speech || !parts.length) return;
    speech.cancel();
    const version = ++this.version;
    const lang = this.document.documentElement.lang || 'en';
    const voices = speech.getVoices().filter((voice) => voice.localService && voice.lang.startsWith(lang.slice(0, 2)));
    const voice = voices.find((v) => v.default) ?? voices[0];
    parts.forEach((part, i) => {
      const said = new SpeechSynthesisUtterance(part);
      said.lang = lang;
      if (voice) said.voice = voice;
      const done = () => version === this.version && this.reading.set(false);
      if (i === parts.length - 1) said.onend = done;
      said.onerror = done;
      speech.speak(said);
    });
    this.reading.set(true);
  }

  stop(): void {
    if (!this.reading()) return;
    this.version++;
    this.speech?.cancel();
    this.reading.set(false);
  }
}
