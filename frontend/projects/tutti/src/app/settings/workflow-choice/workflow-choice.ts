import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, input, model, signal } from '@angular/core';
import { Button, Checkbox, InlineMessage, Skeleton } from '@tutti/components';
import { templatesUrl } from '../../workflows/workflow';

/**
 * Checkboxes for the workflows saved on this computer (L2-285): which ones a client may start.
 * Nothing is saved here; the form around it saves `chosen`.
 */
@Component({
  selector: 'app-workflow-choice',
  imports: [Button, Checkbox, InlineMessage, Skeleton],
  templateUrl: './workflow-choice.html',
  styleUrl: './workflow-choice.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowChoice {
  private readonly http = inject(HttpClient);

  readonly heading = input.required<string>();
  readonly hint = input('');
  readonly endpoint = input(templatesUrl);
  readonly emptyText = input('No saved workflows yet. Save one as a template first.');
  readonly loadingLabel = input('Loading workflows');
  readonly errorText = input("Couldn't load the saved workflows.");
  readonly disabled = input(false);
  readonly chosen = model<readonly string[]>([]);

  protected readonly state = signal<'loading' | 'ready' | 'error'>('loading');
  protected readonly workflows = signal<readonly { id: string; title: string }[]>([]);

  constructor() {
    this.load();
  }

  protected load(): void {
    this.state.set('loading');
    this.http.get<{ id: string; title: string }[]>(this.endpoint()).subscribe({
      next: (workflows) => {
        this.workflows.set(workflows);
        this.state.set('ready');
      },
      error: () => this.state.set('error'),
    });
  }

  /** The chosen workflows that are still saved: what may be sent back to the node. */
  saved(): string[] {
    if (this.state() !== 'ready') return [...this.chosen()];
    return this.chosen().filter((id) => this.workflows().some((w) => w.id === id));
  }

  protected toggle(id: string, on: boolean): void {
    this.chosen.update((list) => (on ? [...list, id] : list.filter((other) => other !== id)));
  }
}
