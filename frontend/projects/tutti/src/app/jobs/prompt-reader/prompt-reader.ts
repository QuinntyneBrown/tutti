import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Button } from '@tutti/components';
import { firstValueFrom } from 'rxjs';
import { JobMetadataGenerator } from '../../core/job-metadata-generator';
import { localExplanation } from './local-explanation';

@Component({
  selector: 'app-prompt-reader',
  imports: [Button],
  templateUrl: './prompt-reader.html',
  styleUrl: './prompt-reader.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PromptReader {
  readonly prompt = input.required<string>();
  readonly title = input('');
  private readonly http = inject(HttpClient);
  private readonly metadata = inject(JobMetadataGenerator);
  private readonly saved = signal<{ prompt: string; text: string } | undefined>(undefined);
  protected readonly explanation = computed(() => {
    const saved = this.saved();
    return saved?.prompt === this.prompt() ? saved.text : localExplanation(this.prompt());
  });

  constructor() {
    effect(cleanup => {
      const prompt = this.prompt();
      let active = true;
      const timer = setTimeout(async () => {
        const stored = await this.lookup(prompt);
        if (!active) return;
        const text = stored || this.valid(await this.metadata.explain(prompt));
        if (active && text) this.saved.set({ prompt, text });
      }, 350);
      cleanup(() => {
        active = false;
        clearTimeout(timer);
      });
    });
  }

  private valid(value: unknown): string {
    const text = typeof value === 'string' ? value.trim().replace(/\s+/g, ' ') : '';
    return text.split(' ').length === 50 ? text : '';
  }

  private async lookup(prompt: string): Promise<string> {
    try {
      const hash = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(prompt));
      const digest = Array.from(new Uint8Array(hash), b => b.toString(16).padStart(2, '0')).join('');
      return this.valid(await firstValueFrom(this.http.get('/api/prompt-explanations/' + digest)));
    } catch {
      return '';
    }
  }
}
