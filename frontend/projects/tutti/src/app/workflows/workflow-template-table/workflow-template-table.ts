import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  input,
  linkedSignal,
  model,
  output,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import {
  Button,
  Dialog,
  DialogFooter,
  InlineMessage,
  Menu,
  RunStatus,
  SortHeader,
  Table,
  type MenuEntry,
  type Sort,
} from '@tutti/components';
import { templatesUrl } from '../workflow';
import { WorkflowFiles } from '../workflow-files';
import { fullDate, relativeDay, type TemplateRow } from '../workflow-list';

/** The Templates tab: open one as a draft, download it, or delete it after a question (L2-293 AC7). */
@Component({
  selector: 'app-workflow-template-table',
  imports: [Button, Dialog, DialogFooter, InlineMessage, Menu, RouterLink, RunStatus, SortHeader, Table],
  templateUrl: './workflow-template-table.html',
  styleUrl: './workflow-template-table.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowTemplateTable {
  private readonly http = inject(HttpClient);
  private readonly destroy = inject(DestroyRef);
  protected readonly files = inject(WorkflowFiles);
  readonly rows = input.required<readonly TemplateRow[]>();
  readonly sort = model.required<Sort>();
  /** The template with this id is gone. */
  readonly deleted = output<string>();
  /** The list is out of date and should be read again. */
  readonly stale = output<void>();

  private readonly askedId = signal('');
  /** The template in the question, as last read: its revision may have changed since the menu opened. */
  protected readonly asking = linkedSignal<TemplateRow | undefined, TemplateRow | undefined>({
    source: () => this.rows().find((row) => row.id === this.askedId()),
    computation: (row, previous) => row ?? previous?.value,
  });
  protected readonly open = signal(false);
  protected readonly deleting = signal(false);
  protected readonly error = signal('');
  protected readonly items = computed<MenuEntry[]>(() => [
    { id: 'download', label: 'Download', icon: 'download', disabled: !!this.files.active() },
    { divider: true },
    { id: 'delete', label: 'Delete', icon: 'trash-2', danger: true },
  ]);

  protected readonly day = relativeDay;
  protected readonly full = fullDate;

  protected jobs(row: TemplateRow): string {
    const word = row.hasPauses || row.hasWorkflows ? 'step' : 'job';
    return row.count + ' ' + word + (row.count === 1 ? '' : 's');
  }

  protected act(action: string, row: TemplateRow): void {
    if (action === 'download') return this.files.download(row.id, true);
    this.error.set('');
    this.askedId.set(row.id);
    this.open.set(true);
  }

  protected remove(): void {
    const row = this.asking();
    if (!row || this.deleting()) return;
    this.deleting.set(true);
    this.error.set('');
    this.http
      .delete(templatesUrl + '/' + row.id, { params: { revision: row.revision } })
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: () => {
          this.deleting.set(false);
          this.open.set(false);
          this.deleted.emit(row.id);
        },
        error: (e: HttpErrorResponse) => {
          this.deleting.set(false);
          this.error.set(e.error?.title || 'Couldn’t delete the template. Try again.');
          // Someone changed it: the next try needs the new revision.
          if (e.status === 409) this.stale.emit();
        },
      });
  }
}
