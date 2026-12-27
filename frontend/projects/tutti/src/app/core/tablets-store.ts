import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Observable, filter, tap } from 'rxjs';
import { RealtimeEvents } from './realtime-events';

/** A tablet the owner paired (L2-304). */
export interface PairedTabletInfo {
  id: string;
  name: string;
  pairedAt: string;
  lastUsedAt?: string | null;
}

export interface PairingCodeInfo {
  code: string;
  expiresAt: string;
}

/** What became of the code that was shown: a tablet used it, or it ended. */
export type PairingNews = { paired: string } | 'expired' | null;

/** The paired tablets and the code that works now, for Settings, Network. It follows what the node does. */
@Injectable({ providedIn: 'root' })
export class TabletsStore {
  private readonly http = inject(HttpClient);
  readonly state = signal<'loading' | 'ready' | 'error'>('loading');
  readonly tablets = signal<readonly PairedTabletInfo[]>([]);
  readonly code = signal<PairingCodeInfo | null>(null);
  readonly news = signal<PairingNews>(null);
  private loaded = false;

  constructor() {
    inject(RealtimeEvents)
      .changes.pipe(
        filter((scopes) => this.loaded && scopes.has('tablets')),
        takeUntilDestroyed(),
      )
      .subscribe(() => this.load(true));
  }

  /** Loads the list. A quiet load keeps what is shown until the answer comes, and when it fails. */
  load(quiet = false): void {
    if (!quiet) {
      this.state.set('loading');
      this.news.set(null);
    }
    this.http.get<{ tablets: PairedTabletInfo[]; code?: PairingCodeInfo | null }>('/api/node/tablets').subscribe({
      next: ({ tablets, code }) => {
        if (this.loaded && this.code() && !code) {
          const known = new Set(this.tablets().map((tablet) => tablet.id));
          const added = tablets.find((tablet) => !known.has(tablet.id));
          this.news.set(added ? { paired: added.name } : 'expired');
        }
        this.loaded = true;
        this.tablets.set(tablets);
        this.code.set(code ?? null);
        this.state.set('ready');
      },
      error: () => {
        if (!quiet) this.state.set('error');
      },
    });
  }

  newCode(): Observable<PairingCodeInfo> {
    return this.http.post<PairingCodeInfo>('/api/node/tablets/code', null).pipe(
      tap((code) => {
        this.news.set(null);
        this.code.set(code);
      }),
    );
  }

  cancelCode(): void {
    this.code.set(null);
    // If this fails, the code ends by itself within five minutes.
    this.http.delete('/api/node/tablets/code').subscribe({ error: () => undefined });
  }

  /** The time of the code is over. */
  expire(): void {
    this.code.set(null);
    this.news.set('expired');
  }

  remove(id: string): Observable<unknown> {
    return this.http.delete(`/api/node/tablets/${encodeURIComponent(id)}`).pipe(
      tap(() => {
        this.news.set(null);
        this.tablets.update((tablets) => tablets.filter((tablet) => tablet.id !== id));
      }),
    );
  }
}
