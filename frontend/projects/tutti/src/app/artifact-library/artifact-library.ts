import { DatePipe } from '@angular/common';
import { HttpClient, httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { NodeInfoStore } from '../core/node-info';
import { PeersStore } from '../core/peers-store';

interface FileRecord {
  id: string;
  name: string;
  description: string;
  size: number;
  updated: string;
  created: string;
  node: string;
  path: string;
  version: string;
  sha256: string;
  contentType: string;
  jobId?: string;
  workflowId?: string;
  localOnly: boolean;
}
interface Results {
  total: number;
  items: { file: FileRecord; available: boolean }[];
}

@Component({
  imports: [FormsModule, RouterLink, DatePipe],
  selector: 'app-artifact-library',
  styleUrl: './artifact-library.scss',
  templateUrl: './artifact-library.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ArtifactLibrary {
  private readonly http = inject(HttpClient);
  readonly local = inject(NodeInfoStore).node;
  readonly peers = inject(PeersStore);
  private readonly root = '/api/artifacts';
  private readonly initial = inject(ActivatedRoute).snapshot.queryParamMap.get('q') ?? '';
  readonly filters = signal<Record<string, string>>({ q: this.initial });
  readonly offset = signal(0);
  readonly list = httpResource<Results>(() => {
    const params = new URLSearchParams({ take: '25', skip: String(this.offset()) });
    for (const [key, value] of Object.entries(this.filters())) if (value) params.set(key, value);
    return this.root + '?' + params;
  });
  readonly selected = signal('');
  readonly mode = signal('');
  readonly message = signal('');
  readonly error = signal('');
  readonly progress = signal<number | null>(null);
  readonly preview = signal('');
  readonly picture = signal('');
  private uploadRequest?: XMLHttpRequest;
  showFilters = false;
  name = '';
  description = '';

  constructor() {
    inject(DestroyRef).onDestroy(() => this.cancel());
  }

  change(key: string, value: unknown) {
    this.filters.update((old) => ({ ...old, [key]: String(value ?? '') }));
    this.offset.set(0);
    this.open('');
  }
  activeFilters() {
    return Object.entries(this.filters()).some(([key, val]) => key !== 'sort' && !!val);
  }
  clear() {
    this.filters.set({});
    this.offset.set(0);
    this.open('');
  }
  node(id: string) {
    return this.local()?.nodeId === id
      ? this.local()?.name
      : (this.peers.peers().find((p) => p.nodeId === id)?.name ?? id);
  }
  size(n: number) {
    return n < 1024
      ? n + ' B'
      : n < 1048576
        ? (n / 1024).toFixed(1) + ' KB'
        : (n / 1048576).toFixed(1) + ' MB';
  }
  open(id: string) {
    this.selected.set(id);
    this.mode.set('');
    this.message.set('');
    this.error.set('');
    this.preview.set('');
    this.picture.set('');
  }
  edit(file: FileRecord) {
    this.name = file.name;
    this.description = file.description;
    this.mode.set('edit');
  }
  async save(file: FileRecord, remove = false) {
    const path = this.root + '/' + file.id;
    try {
      if (remove) await firstValueFrom(this.http.delete(path));
      else
        await firstValueFrom(
          this.http.patch(path, { name: this.name, description: this.description }),
        );
      this.open(remove ? '' : file.id);
      if (remove && this.list.value()?.items.length === 1)
        this.offset.update((v) => Math.max(0, v - 25));
      this.list.reload();
      this.message.set(remove ? 'Artifact deleted.' : 'Changes saved.');
    } catch {
      this.error.set('Couldn’t save changes. Check the filename and try again.');
    }
  }
  async copy(file: FileRecord) {
    try {
      await navigator.clipboard.writeText(new URL(file.path, location.origin).href);
      this.message.set('URL copied.');
    } catch {
      this.error.set('Copy this URL: ' + location.origin + file.path);
    }
  }
  async read(file: FileRecord) {
    this.error.set('');
    try {
      const blob = await firstValueFrom(
        this.http.get(file.path + '?version=' + file.version, {
          responseType: 'blob',
          headers: { Range: 'bytes=0-262143' },
        }),
      );
      if (this.selected() !== file.id) return;
      if (/\.(png|jpe?g|webp|gif)$/i.test(file.name) && file.size <= 262144) {
        const reader = new FileReader();
        reader.onload = () => {
          if (this.selected() === file.id)
            this.picture.set(
              String(reader.result).replace(
                'application/octet-stream',
                'image/' + file.name.split('.').pop(),
              ),
            );
        };
        reader.readAsDataURL(blob);
      } else if (/\.(txt|jsonl?|csv|md|log|xml|yaml|yml|tsv|html|js|css)$/i.test(file.name)) {
        const text = await blob.text();
        if (this.selected() === file.id)
          this.preview.set(
            (text || 'Empty file') + (file.size > blob.size ? '\n… Preview truncated' : ''),
          );
      } else this.preview.set('Download this file to view its contents.');
    } catch {
      this.error.set('Preview unavailable. Reconnect the source computer and try again.');
    }
  }
  cancel() {
    this.uploadRequest?.abort();
    this.progress.set(null);
  }
  upload(file?: File, replacing?: FileRecord) {
    if (!file || this.progress() !== null) return;
    this.error.set('');
    this.message.set('');
    this.progress.set(0);
    const xhr = (this.uploadRequest = new XMLHttpRequest());
    xhr.open(
      replacing ? 'PUT' : 'POST',
      replacing
        ? this.root + '/' + replacing.id + '/content'
        : this.root + '?name=' + encodeURIComponent(file.name),
    );
    const token = document.cookie
      .split('; ')
      .find((c) => c.startsWith('__Host-Tutti-CSRF='))
      ?.split('=')[1];
    if (token) xhr.setRequestHeader('X-CSRF-Token', decodeURIComponent(token));
    xhr.upload.onprogress = (e) => {
      if (e.lengthComputable) this.progress.set(Math.round((e.loaded * 100) / e.total));
    };
    xhr.onloadend = () => {
      this.progress.set(null);
      this.uploadRequest = undefined;
    };
    xhr.onerror = () => this.error.set('Upload interrupted. Try again.');
    xhr.onload = () => {
      if (xhr.status < 200 || xhr.status >= 300) {
        this.error.set(
          xhr.status === 413
            ? 'File exceeds the configured size limit.'
            : 'Upload failed. Check the name, file contents and available storage.',
        );
        return;
      }
      this.clear();
      this.list.reload();
      this.message.set(replacing ? 'File replaced.' : 'File uploaded.');
    };
    xhr.send(file);
  }
}
