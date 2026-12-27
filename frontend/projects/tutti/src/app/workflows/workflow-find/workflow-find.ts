import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  input,
  linkedSignal,
  model,
} from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Button, Dialog, DialogFooter, Icon, InlineMessage, RunStatus, TextField } from '@tutti/components';
import { WorkflowFiles } from '../workflow-files';
import { byLastRun, matches, sorted, type RunRow, type TemplateRow } from '../workflow-list';

/** Opens a template or a recent run, or starts a new workflow, from the keyboard (L2-296). */
@Component({
  selector: 'app-workflow-find',
  imports: [Button, Dialog, DialogFooter, Icon, InlineMessage, RouterLink, RunStatus, TextField],
  templateUrl: './workflow-find.html',
  styleUrl: './workflow-find.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowFind {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly router = inject(Router);
  protected readonly files = inject(WorkflowFiles);
  readonly open = model.required<boolean>();
  readonly templates = input.required<readonly TemplateRow[]>();
  readonly runs = input.required<readonly RunRow[]>();

  /** Empty each time the dialog opens. */
  protected readonly search = linkedSignal({ source: this.open, computation: () => '' });
  protected readonly query = computed(() => this.search().trim());
  private readonly limit = computed(() => (this.query() ? 8 : 5));
  protected readonly foundTemplates = computed(() =>
    byLastRun(this.templates().filter((row) => matches(row, this.query(), ''))).slice(0, this.limit()),
  );
  protected readonly foundRuns = computed(() =>
    sorted(
      this.runs().filter((row) => matches(row, this.query(), '')),
      { key: 'start', direction: 'desc' },
      (row) => Date.parse(row.createdAt),
    ).slice(0, this.limit()),
  );
  protected readonly count = computed(() => this.foundTemplates().length + this.foundRuns().length);

  /** Arrow keys walk through the search box and the results; Enter in the box takes the first. */
  protected onKeydown(event: KeyboardEvent): void {
    if (event.isComposing) return;
    const links = [...this.host.nativeElement.querySelectorAll<HTMLElement>('.find__result')];
    const at = links.indexOf(document.activeElement as HTMLElement);
    if (event.key === 'Enter' && at < 0) {
      event.preventDefault();
      this.openFirst();
    } else if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      const next = Math.min(at + (event.key === 'ArrowDown' ? 1 : -1), links.length - 1);
      (next < 0 ? this.host.nativeElement.querySelector<HTMLElement>('input[type=search]') : links[next])?.focus();
    }
  }

  /** Uses the results, not the drawn links: those can be a keystroke behind. */
  private openFirst(): void {
    const [template] = this.foundTemplates();
    const [run] = this.foundRuns();
    if (template) void this.router.navigate(['/workflows/new'], { queryParams: { template: template.id } });
    else if (run) void this.router.navigate(['/workflows', run.id]);
  }
}
