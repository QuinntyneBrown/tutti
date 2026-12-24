import type { Page } from '@playwright/test';

/** The running app and what the browser holds for it: the service worker, its storage and the manifest. */
export class AppShellPage {
  constructor(readonly page: Page) {}

  async open(url = '/'): Promise<void> {
    await this.page.goto(url);
    await this.page.locator('app-root > *').first().waitFor();
  }

  /** Waits until the worker controls this page, and answers its script, scope and cache mode. */
  async controllingWorker() {
    await this.page.waitForFunction(() => navigator.serviceWorker.controller !== null);
    return this.page.evaluate(async () => {
      const registration = await navigator.serviceWorker.ready;
      return {
        script: new URL(navigator.serviceWorker.controller!.scriptURL).pathname,
        scope: new URL(registration.scope).pathname,
        updateViaCache: registration.updateViaCache,
      };
    });
  }

  /** Checks for a new worker and waits for it to take this page over. */
  updateWorker(): Promise<void> {
    return this.page.evaluate(async () => {
      const taken = new Promise<void>((resolve) =>
        navigator.serviceWorker.addEventListener('controllerchange', () => resolve(), { once: true }),
      );
      await (await navigator.serviceWorker.ready).update();
      await taken;
    });
  }

  /** What any script of this origin finds in Cache Storage and IndexedDB. */
  stored(): Promise<{ caches: string[]; databases: string[] }> {
    return this.page.evaluate(async () => ({
      caches: await caches.keys(),
      databases: (await indexedDB.databases()).map((d) => d.name ?? ''),
    }));
  }
}
