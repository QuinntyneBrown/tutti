import type { Locator, Page } from '@playwright/test';

export class OfflinePage {
  readonly heading: Locator;
  readonly tryAgain: Locator;

  constructor(readonly page: Page) {
    this.heading = page.getByRole('heading', { name: "Can't reach Tutti on this computer" });
    this.tryAgain = page.getByRole('link', { name: 'Try again' });
  }
}
