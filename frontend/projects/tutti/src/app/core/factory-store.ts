import { DestroyRef, Injectable, inject, signal } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { filter } from 'rxjs';
import { RealtimeEvents } from './realtime-events';

/** GET /api/factory (L2-004): the factory this computer is a member of. */
export interface Factory {
  factoryId: string;
  name: string;
}

/**
 * `member`: in a factory. `none`: in no factory (GET /api/factory is 404, L2-006 AC1).
 * `unavailable`: the node did not answer, so membership is not known; the factory page shows
 * that Tutti isn't running rather than sending the user to /welcome.
 */
export type Membership = 'unknown' | 'member' | 'none' | 'unavailable';

/** This computer's factory membership: loaded once for the route guards, reloaded on the `factory` scope. */
@Injectable({ providedIn: 'root' })
export class FactoryStore {
  private readonly http = inject(HttpClient);
  readonly membership = signal<Membership>('unknown');
  readonly factory = signal<Factory | null>(null);
  private loading: Promise<Membership> | null = null;

  constructor() {
    const sub = inject(RealtimeEvents)
      .changes.pipe(filter((scopes) => scopes.has('factory')))
      .subscribe(() => void this.load());
    inject(DestroyRef).onDestroy(() => sub.unsubscribe());
  }

  /** The membership, loading it the first time. */
  ready(): Promise<Membership> {
    const known = this.membership();
    if (known !== 'unknown') return Promise.resolve(known);
    return this.loading ?? this.load();
  }

  load(): Promise<Membership> {
    this.loading = new Promise<Membership>((resolve) => {
      this.http.get<Factory>('/api/factory').subscribe({
        next: (factory) => resolve(this.joined(factory)),
        error: (error: HttpErrorResponse) => {
          if (error.status === 404) {
            resolve(this.left());
          } else {
            this.factory.set(null);
            this.membership.set('unavailable');
            resolve('unavailable');
          }
        },
      });
    }).finally(() => (this.loading = null));
    return this.loading;
  }

  /** Records a factory this computer created or joined. */
  joined(factory: Factory): Membership {
    this.factory.set(factory);
    this.membership.set('member');
    return 'member';
  }

  /** Records that this computer left its factory. */
  left(): Membership {
    this.factory.set(null);
    this.membership.set('none');
    return 'none';
  }
}
