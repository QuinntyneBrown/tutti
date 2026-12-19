import { DestroyRef, Injectable, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { filter } from 'rxjs';
import { RealtimeEvents } from './realtime-events';

export interface NodeInfo {
  nodeId: string;
  name: string;
}

export type LoadState = 'loading' | 'ready' | 'error';

/** Loads this computer's identity (GET /api/node) for the page frame; reloads on the `node` scope. */
@Injectable({ providedIn: 'root' })
export class NodeInfoStore {
  private readonly http = inject(HttpClient);
  readonly state = signal<LoadState>('loading');
  readonly node = signal<NodeInfo | null>(null);

  constructor() {
    const sub = inject(RealtimeEvents)
      .changes.pipe(filter((scopes) => scopes.has('node')))
      .subscribe(() => this.load());
    inject(DestroyRef).onDestroy(() => sub.unsubscribe());
  }

  load(): void {
    this.state.set('loading');
    this.http.get<NodeInfo>('/api/node').subscribe({
      next: (node) => {
        this.node.set(node);
        this.state.set('ready');
      },
      error: () => this.state.set('error'),
    });
  }
}
