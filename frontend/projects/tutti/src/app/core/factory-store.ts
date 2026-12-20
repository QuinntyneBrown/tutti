import { DestroyRef, Injectable, InjectionToken, inject, signal } from '@angular/core';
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
 * `local`: the node does not serve membership yet, so this computer is its own factory.
 */
export type Membership = 'unknown' | 'member' | 'none' | 'local';

/**
 * Whether a 404 from GET /api/factory means "in no factory" (L2-006 AC1).
 *
 * TODO(issue 040): the node does not serve GET /api/factory yet (issues 038, 039), so every
 * node answers 404. Until it does, a 404 means "this computer's local factory" and the welcome
 * redirect stays off, so /jobs keeps working. Set this to true when issue 038 lands.
 */
export const MEMBERSHIP_404_MEANS_NONE = new InjectionToken<boolean>('MEMBERSHIP_404_MEANS_NONE', {
  providedIn: 'root',
  factory: () => false,
});

/** This computer's factory membership: loaded once for the route guards, reloaded on the `factory` scope. */
@Injectable({ providedIn: 'root' })
export class FactoryStore {
  private readonly http = inject(HttpClient);
  private readonly served = inject(MEMBERSHIP_404_MEANS_NONE);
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
          if (error.status === 404 && this.served) {
            resolve(this.left());
          } else {
            // 404 before the API is served, or the node did not answer: stay on this computer's own factory.
            this.factory.set(null);
            this.membership.set('local');
            resolve('local');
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
