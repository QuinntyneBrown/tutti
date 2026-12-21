import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Button, Icon, IconButton, Skeleton, Spinner } from '@tutti/components';
import { templatesUrl, type WorkflowTemplateSummary } from '../workflow';
import { WorkflowFiles } from '../workflow-files';

@Component({
  selector: 'app-workflow-templates',
  imports: [Button, Icon, IconButton, RouterLink, Skeleton, Spinner],
  templateUrl: './workflow-templates.html',
  styleUrl: './workflow-templates.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowTemplates {
  private readonly http = inject(HttpClient);
  private readonly destroy = inject(DestroyRef);
  protected readonly files = inject(WorkflowFiles);
  protected readonly templates = signal<WorkflowTemplateSummary[]>([]);
  protected readonly confirming = signal('');
  protected readonly loading = signal(false);
  protected readonly deleting = signal(false);
  protected readonly error = signal('');

  constructor() {
    this.load();
  }

  protected load(): void {
    this.error.set('');
    this.confirming.set('');
    this.loading.set(true);
    this.http
      .get<WorkflowTemplateSummary[]>(templatesUrl)
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: (items) => {
          this.templates.set(items);
          this.loading.set(false);
        },
        error: () => {
          this.loading.set(false);
          this.error.set('Couldn’t load templates.');
        },
      });
  }

  protected remove(item: WorkflowTemplateSummary): void {
    if (this.deleting() || this.confirming() !== item.id) return;
    this.deleting.set(true);
    this.http
      .delete(templatesUrl + '/' + item.id, { params: { revision: item.revision } })
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: () => {
          this.templates.update((items) => items.filter((t) => t.id !== item.id));
          this.deleting.set(false);
          this.confirming.set('');
        },
        error: (e: HttpErrorResponse) => {
          this.deleting.set(false);
          this.confirming.set('');
          this.error.set(e.error?.title || 'Couldn’t delete the template.');
        },
      });
  }
}
