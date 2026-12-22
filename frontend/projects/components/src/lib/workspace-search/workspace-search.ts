import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  afterRenderEffect,
  computed,
  input,
  linkedSignal,
  output,
  resource,
  signal,
  viewChild,
  viewChildren,
} from '@angular/core';
import { uniqueId } from '../form-field/form-field-context';
import { List } from '../list/list';
import { TextField } from '../text-field/text-field';

export type WorkspaceSearchResult =
  | { readonly kind: 'object'; readonly id: string; readonly name: string }
  | { readonly kind: 'annotation'; readonly id: string; readonly objectId: string; readonly text: string };

/** Return only matches the current user can open. Forward the signal to cancellable work. */
export type WorkspaceSearchProvider = (
  term: string,
  signal: AbortSignal,
) => Promise<readonly WorkspaceSearchResult[]>;

@Component({
  selector: 'tutti-workspace-search',
  imports: [TextField, List],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styleUrl: './workspace-search.scss',
  templateUrl: './workspace-search.html',
  host: { class: 'workspace-search' },
})
export class WorkspaceSearch {
  readonly provider = input.required<WorkspaceSearchProvider>();
  readonly chosen = output<WorkspaceSearchResult>();

  protected readonly query = signal('');
  protected readonly listId = uniqueId('workspace-search');
  protected readonly open = signal(false);
  private readonly field = viewChild.required(TextField, { read: ElementRef });
  private readonly options = viewChildren<ElementRef<HTMLElement>>('option');
  private readonly term = computed(() => this.query().trim());
  private readonly results = resource({
    params: () => this.open() && this.term() ? { term: this.term(), provider: this.provider() } : undefined,
    loader: async ({ params, abortSignal }) => {
      // Invalidate the previous request immediately, even during the next typing pause.
      await new Promise<void>((resolve) => {
        const timer = setTimeout(resolve, 250);
        abortSignal.addEventListener('abort', () => {
          clearTimeout(timer);
          resolve();
        }, { once: true });
      });
      abortSignal.throwIfAborted();
      return params.provider(params.term, abortSignal);
    },
  });

  protected readonly rows = computed(() => {
    if (!this.results.hasValue()) return [];
    const hits = this.results.value();
    const objects = hits.filter(hit => hit.kind === 'object');
    const notes = hits.filter(hit => hit.kind === 'annotation');
    const literal = new RegExp(this.term().replace(/[.*+?^${}()|[\]\\]/g, '\\$&'), 'iu');
    return [...objects, ...notes].map(hit => {
      const text = hit.kind === 'object' ? hit.name : hit.text;
      const match = literal.exec(text);
      return {
        hit,
        before: match ? text.slice(0, match.index) : text,
        match: match?.[0],
        after: match ? text.slice(match.index + match[0].length) : '',
      };
    });
  });

  protected readonly message = computed(() => {
    switch (this.results.status()) {
      case 'loading': return 'Searching…';
      case 'error': return 'Search failed. Edit the term to retry.';
      case 'resolved': {
        const count = this.rows().length;
        if (!count) return 'No matches. Try a different term.';
        return count === 1 ? '1 result' : `${count} results`;
      }
      default: return '';
    }
  });

  protected readonly active = linkedSignal({ source: this.rows, computation: () => 0 });

  constructor() {
    // TextField owns the native input. Only this instance participates in the listbox.
    afterRenderEffect(() => {
      const input: HTMLInputElement = this.field().nativeElement.querySelector('input');
      const option = this.options()[this.active()]?.nativeElement;
      input.setAttribute('role', 'combobox');
      input.setAttribute('aria-autocomplete', 'list');
      input.setAttribute('aria-expanded', String(!!option));
      if (option) {
        input.setAttribute('aria-controls', this.listId);
        input.setAttribute('aria-activedescendant', option.id);
        option.scrollIntoView?.({ block: 'nearest' });
      } else {
        input.removeAttribute('aria-controls');
        input.removeAttribute('aria-activedescendant');
      }
    });
  }

  protected onKeydown(event: KeyboardEvent): void {
    if (event.isComposing) return;
    if (event.key === 'Escape' && this.open() && this.term()) {
      event.preventDefault();
      event.stopPropagation();
      this.open.set(false);
      return;
    }

    const rows = this.rows();
    if (!rows.length) return;
    switch (event.key) {
      case 'ArrowDown':
        event.preventDefault();
        this.active.update(index => Math.min(index + 1, rows.length - 1));
        break;
      case 'ArrowUp':
        event.preventDefault();
        this.active.update(index => Math.max(index - 1, 0));
        break;
      case 'Enter':
        event.preventDefault();
        this.choose(rows[this.active()].hit);
        break;
    }
  }

  protected choose(hit: WorkspaceSearchResult): void {
    this.open.set(false);
    this.query.set('');
    this.chosen.emit(hit);
  }
}
