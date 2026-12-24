import type { Locator, Page } from '@playwright/test';

/** Settings' About block, with a stand-in for the browser's install offer, which automation cannot open. */
export class InstallSettingsPage {
  readonly drawer: Locator;
  readonly button: Locator;
  readonly help: Locator;

  constructor(readonly page: Page) {
    this.drawer = page.getByRole('dialog', { name: 'This computer' });
    this.button = this.drawer.getByRole('button', { name: 'Install Tutti' });
    this.help = this.drawer.getByText('Open Tutti in its own window, from your Start menu, Dock or app launcher.');
  }

  /** Makes the page report another display mode, as an installed app does. Call before opening it. */
  async runAsApp(mode: 'standalone' | 'minimal-ui' | 'fullscreen'): Promise<void> {
    await this.page.addInitScript((shown) => {
      const real = window.matchMedia.bind(window);
      window.matchMedia = (query) => {
        const list = real(query);
        if (query.includes(`(display-mode: ${shown})`)) Object.defineProperty(list, 'matches', { value: true });
        return list;
      };
    }, mode);
  }

  async open(): Promise<void> {
    await this.page.goto('/settings');
    await this.drawer.waitFor();
    await this.drawer.getByText('Version').waitFor();
  }

  /** What Chrome and Edge fire when the app can be installed; `answer` stands for the person's choice. */
  async offer(): Promise<void> {
    await this.page.evaluate(() => {
      const state = window as unknown as { prompts: number; answer: (outcome: string) => void };
      state.prompts = 0;
      const event = new Event('beforeinstallprompt', { cancelable: true });
      const userChoice = new Promise((resolve) => (state.answer = (outcome) => resolve({ outcome })));
      Object.assign(event, { prompt: async () => void state.prompts++, userChoice });
      window.dispatchEvent(event);
    });
  }

  prompts(): Promise<number> {
    return this.page.evaluate(() => (window as unknown as { prompts: number }).prompts);
  }

  answer(outcome: 'accepted' | 'dismissed'): Promise<void> {
    return this.page.evaluate((o) => (window as unknown as { answer: (o: string) => void }).answer(o), outcome);
  }

  appInstalled(): Promise<void> {
    return this.page.evaluate(() => void window.dispatchEvent(new Event('appinstalled')));
  }
}
