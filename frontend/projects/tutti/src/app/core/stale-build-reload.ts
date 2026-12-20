import { ErrorHandler, Injectable } from '@angular/core';

const RELOADED_AT = 'tutti.staleBuildReloadAt';

/** True for the errors a tab gets when it asks for a chunk that a redeploy removed (089). */
export function isStaleChunkError(error: unknown): boolean {
  const text = error instanceof Error ? `${error.name} ${error.message}` : String(error);
  return /NG0750|Failed to fetch dynamically imported module|error loading dynamically imported module|Importing a module script failed|ChunkLoadError/i.test(
    text,
  );
}

/**
 * Reloads the page once when a lazy chunk fails to load, so a tab opened before a redeploy picks up the
 * new build instead of leaving New job, a job drawer or Settings dead (089). A second failure within
 * 30 s is only logged, so a chunk that is really missing never loops the page.
 */
@Injectable()
export class StaleBuildReload extends ErrorHandler {
  override handleError(error: unknown): void {
    super.handleError(error);
    if (!isStaleChunkError(error)) return;
    const last = Number(sessionStorage.getItem(RELOADED_AT) ?? 0);
    if (Date.now() - last < 30_000) return;
    sessionStorage.setItem(RELOADED_AT, String(Date.now()));
    location.reload();
  }
}
