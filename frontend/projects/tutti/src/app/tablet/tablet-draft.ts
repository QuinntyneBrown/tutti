import { Injectable, signal } from '@angular/core';
import type { ModelTier } from '../core/model-tiers';
import type { RepositoryTile } from './tablet-view';

/** The job that the owner is writing in tablet mode. It stays when they look at another page (L2-300 AC5). */
@Injectable({ providedIn: 'root' })
export class TabletDraft {
  readonly prompt = signal('');
  readonly modelTier = signal<ModelTier | ''>('');
  readonly repository = signal<RepositoryTile | null>(null);

  reset(): void {
    this.prompt.set('');
    this.modelTier.set('');
    this.repository.set(null);
  }
}
