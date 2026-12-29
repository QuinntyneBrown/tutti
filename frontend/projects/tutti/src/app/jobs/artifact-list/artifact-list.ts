import { HttpClient, httpResource } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  input,
  linkedSignal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Button, Icon, Spinner } from '@tutti/components';

interface Artifact {
  id: string;
  name: string;
  size: number;
}

interface Group {
  jobId: string;
  title: string;
  cardId?: number;
  taskNumber?: number;
  files: Artifact[];
}

type Action = 'Download' | 'Downloading…' | 'Try again';

function fileSize(bytes: number): string {
  if (bytes < 1024) return bytes + ' B';
  const mb = bytes >= 1024 * 1024;
  return Number((bytes / (mb ? 1024 * 1024 : 1024)).toFixed(1)) + (mb ? ' MB' : ' KB');
}

/** L2-097. Both views resolve files by ID, even when jobs publish the same filename. */
@Component({
  imports: [Button, Icon, RouterLink, Spinner],
  selector: 'app-artifact-list',
  styleUrl: './artifact-list.scss',
  templateUrl: './artifact-list.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ArtifactList {
  readonly id = input.required<string>();
  readonly scope = input<'jobs' | 'workflows'>('jobs');
  readonly revision = input('');
  private readonly http = inject(HttpClient);
  private readonly destroy = inject(DestroyRef);
  private readonly injector = inject(Injector);
  protected readonly run = computed(() => this.scope() === 'workflows');
  private readonly base = computed(
    () => '/api/' + this.scope() + '/' + encodeURIComponent(this.id()) + '/artifacts',
  );
  protected readonly list = httpResource<Group[]>(() => {
    this.revision(); // Refresh only when another job finishes, independent of run polling.
    return { url: this.base() };
  });
  protected readonly actions = linkedSignal<string, Partial<Record<string, Action>>>({
    source: this.base,
    computation: () => ({}),
  });
  protected readonly groups = computed(() => {
    if (!this.list.hasValue()) return [];
    return this.list.value().map((group) => {
      const task = group.taskNumber ? ' · Task ' + group.taskNumber : '';
      const label = this.run() ? 'Job ' + group.cardId + task + ' · ' + group.title : '';
      const prefix = this.base() + (this.run() ? '/' + encodeURIComponent(group.jobId) : '');
      return {
        jobId: group.jobId,
        label,
        files: group.files.map((file) => ({
          ...file,
          url: prefix + '/' + encodeURIComponent(file.id),
          sizeLabel: fileSize(file.size),
          description: file.name + (label ? ' from ' + label : ''),
        })),
      };
    });
  });
  protected readonly count = computed(() =>
    this.groups().reduce((sum, g) => sum + g.files.length, 0),
  );

  protected download(file: Artifact & { url: string }, event: Event): void {
    if (file.size > 16 * 1024 * 1024) {
      const download = document.createElement('a');
      download.href = file.url;
      download.download = file.name;
      download.click();
      return;
    }
    const button = event.currentTarget as HTMLButtonElement;
    const scope = this.base();
    const focused = document.activeElement === button;
    const update = (action: Action) =>
      this.actions.update((state) => ({ ...state, [file.url]: action }));
    const finish = (action: Action) => {
      if (scope !== this.base()) return;
      update(action);
      // A native disabled button loses keyboard focus. Restore it unless the user moved on.
      if (focused)
        afterNextRender(
          () => {
            if (document.activeElement === document.body && button.isConnected)
              button.focus({ preventScroll: true });
          },
          { injector: this.injector },
        );
    };
    update('Downloading…');
    this.http
      .get(file.url, { responseType: 'blob' })
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: (blob) => {
          if (scope !== this.base()) return;
          if (blob.type !== 'application/octet-stream' || blob.size !== file.size)
            return finish('Try again');
          const link = document.createElement('a');
          link.href = URL.createObjectURL(blob);
          link.download = file.name;
          link.click();
          setTimeout(() => URL.revokeObjectURL(link.href), 1000);
          finish('Download');
        },
        error: () => finish('Try again'),
      });
  }
}
