import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { EMPTY, Subscription, expand } from 'rxjs';

const key = 'tutti.githubOwner';
const defaultOwner = 'QuinntyneBrown';

export function validOwner(name: string): boolean {
  return name.length <= 39 && /^[a-z0-9]+(?:-[a-z0-9]+)*$/i.test(name);
}

function savedOwner(): string {
  try {
    const saved = localStorage.getItem(key);
    if (saved && validOwner(saved)) return saved;
  } catch { /* Storage may be disabled. */ }
  return defaultOwner;
}

interface Page { names: string[]; next?: string | null }

@Injectable({ providedIn: 'root' })
export class GitHubRepositories {
  private readonly http = inject(HttpClient);
  private request?: Subscription;
  private expires = 0;
  readonly owner = signal(savedOwner());
  readonly names = signal<string[]>([]);
  readonly loading = signal(false);
  readonly failed = signal(false);

  save(owner: string): void {
    if (owner === this.owner()) return;
    this.request?.unsubscribe();
    this.owner.set(owner);
    this.names.set([]);
    this.loading.set(false);
    this.failed.set(false);
    this.expires = 0;
    try { localStorage.setItem(key, owner); } catch { /* Keep the in-memory preference. */ }
  }

  load(): void {
    if (this.loading() || Date.now() < this.expires) return;
    this.loading.set(true);
    this.failed.set(false);
    this.names.set([]);
    const owner = this.owner();
    const page = (after?: string) => this.http.get<Page>('/api/github/repositories', {
      params: after ? { owner, after } : { owner },
    });
    this.request = page().pipe(expand(result => result.next ? page(result.next) : EMPTY)).subscribe({
      next: result => this.names.update(names => [...new Set([...names, ...result.names])]),
      error: () => {
        this.failed.set(true);
        this.loading.set(false);
      },
      complete: () => {
        this.expires = Date.now() + 5 * 60_000;
        this.loading.set(false);
      },
    });
  }
}
