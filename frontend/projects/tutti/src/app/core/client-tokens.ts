import { HttpClient } from '@angular/common/http';
import { DestroyRef, Injectable, inject, signal } from '@angular/core';
import { Observable, filter, tap } from 'rxjs';
import type { TokenState } from '@tutti/components';
import { RealtimeEvents } from './realtime-events';

/** One client token as GET /api/client-tokens lists it (L2-059): never the token itself. */
export interface ClientTokenInfo {
  id: string;
  name: string;
  /** The first 4 characters after `tutti_`. */
  prefix: string;
  createdAt: string;
  lastUsedAt?: string | null;
  revokedAt?: string | null;
  allowedOrigins: string[];
  /** The saved workflows it may start (L2-285). */
  workflows?: string[];
  /** The saved job templates it may start (L2-317). */
  jobTemplates?: string[];
}

/** POST /api/client-tokens answers the whole token, once. */
export interface CreatedClientToken {
  id: string;
  name: string;
  prefix: string;
  token: string;
  createdAt: string;
}

/**
 * This computer's client tokens (L2-059), from the owner routes GET and POST /api/client-tokens.
 * A created token joins the list at once; its secret is handed to the caller and never kept here.
 * Once loaded, the list reloads quietly when the node says the `client-tokens` scope changed, as
 * it does when a client signs in for the first time in a minute (L2-060 AC1).
 */
@Injectable({ providedIn: 'root' })
export class ClientTokensStore {
  private readonly http = inject(HttpClient);
  readonly state = signal<'loading' | 'ready' | 'error'>('loading');
  readonly tokens = signal<readonly ClientTokenInfo[]>([]);
  private loaded = false;

  constructor() {
    const sub = inject(RealtimeEvents)
      .changes.pipe(filter((scopes) => this.loaded && scopes.has('client-tokens')))
      .subscribe(() => this.load(true));
    inject(DestroyRef).onDestroy(() => sub.unsubscribe());
  }

  /** Loads the list; a quiet reload keeps what is shown until the answer comes, and keeps it on failure. */
  load(quiet = false): void {
    if (!quiet) this.state.set('loading');
    this.http.get<ClientTokenInfo[]>('/api/client-tokens').subscribe({
      next: (tokens) => {
        this.loaded = true;
        this.tokens.set(tokens);
        this.state.set('ready');
      },
      error: () => {
        if (!quiet) this.state.set('error');
      },
    });
  }

  /** Renames a token (L2-061); the list shows the new name at once. */
  rename(id: string, name: string): Observable<ClientTokenInfo> {
    return this.update(id, { name });
  }

  /** Changes a client's name, its web app origins (L2-078), workflows (L2-285) and job templates (L2-317). */
  update(id: string, change: { name?: string; allowedOrigins?: string[]; workflows?: string[]; jobTemplates?: string[] }): Observable<ClientTokenInfo> {
    return this.http.patch<ClientTokenInfo>(`/api/client-tokens/${encodeURIComponent(id)}`, change).pipe(tap((t) => this.replace(t)));
  }

  /** Revokes a token (L2-061); it stays listed as revoked. */
  revoke(id: string): Observable<ClientTokenInfo> {
    return this.http.delete<ClientTokenInfo>(`/api/client-tokens/${encodeURIComponent(id)}`).pipe(tap((t) => this.replace(t)));
  }

  private replace(token: ClientTokenInfo): void {
    this.tokens.update((list) => list.map((t) => (t.id === token.id ? token : t)));
  }

  create(name: string): Observable<CreatedClientToken> {
    return this.http.post<CreatedClientToken>('/api/client-tokens', { name }).pipe(
      tap(({ id, name, prefix, createdAt }) =>
        this.tokens.update((tokens) => [{ id, name, prefix, createdAt, lastUsedAt: null, revokedAt: null, allowedOrigins: [] }, ...tokens]),
      ),
    );
  }
}

/** Active, Never used or Revoked (L2-059). */
export function tokenState(token: ClientTokenInfo): TokenState {
  if (token.revokedAt) return 'revoked';
  return token.lastUsedAt ? 'active' : 'never-used';
}

const DATE = new Intl.DateTimeFormat('en-GB', { day: 'numeric', month: 'short', year: 'numeric' });

/** A day as the Settings page shows it: "12 Mar 2025". */
export function shortDate(iso: string): string {
  return DATE.format(new Date(iso));
}

/** When a token was last used: "just now", "2 min ago", "3 h ago", "Yesterday, 18:42", else its date. */
export function lastUsedText(iso: string, now: number): string {
  const at = new Date(iso);
  const ms = now - at.getTime();
  if (ms < 60_000) return 'just now';
  if (ms < 3_600_000) return `${Math.floor(ms / 60_000)} min ago`;
  const today = new Date(now);
  const sameDay = (a: Date, b: Date) => a.toDateString() === b.toDateString();
  if (sameDay(at, today)) return `${Math.floor(ms / 3_600_000)} h ago`;
  const yesterday = new Date(now);
  yesterday.setDate(yesterday.getDate() - 1);
  if (sameDay(at, yesterday)) return `Yesterday, ${at.toTimeString().slice(0, 5)}`;
  return shortDate(iso);
}

/** "no web origins", "1 web origin", "2 web origins". */
export function originsText(count: number): string {
  if (count === 0) return 'no web origins';
  return `${count} web ${count === 1 ? 'origin' : 'origins'}`;
}

/** The failure message of the Settings page's saves. */
export const SAVE_FAILED = "Couldn't save. The Tutti service on this computer isn't answering — try again in a few seconds.";

/** The most web app origins one client may have (L2-078). */
export const MAX_ORIGINS = 10;

/** What an origin must look like (L2-078 AC5). */
export const ORIGIN_RULE = 'Enter an origin like https://kitchen.local:5173 — scheme and host, no path.';

/**
 * A web app origin as a browser sends it (L2-078): `http` or `https`, a host and an optional port, lower case, without a
 * default port or a trailing `/`; null for anything else (no scheme, a path, a query, user info or `*`). The node checks
 * the same rules.
 */
export function normalizeOrigin(value: string): string | null {
  const text = value.trim().replace(/\/$/, '');
  if (!/^https?:\/\/[^/\s?#@*]+$/i.test(text)) return null;
  try {
    const url = new URL(text);
    return url.hostname ? url.origin : null;
  } catch {
    return null;
  }
}
