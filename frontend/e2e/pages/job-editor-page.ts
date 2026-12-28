import { expect, type Locator, type Page } from '@playwright/test';

export class JobEditorPageObject {
  readonly searchInput: Locator;
  readonly viewport: Locator;
  readonly renderedRows: Locator;
  readonly promptModeButton: Locator;
  readonly jsonModeButton: Locator;
  readonly titleInput: Locator;

  constructor(private readonly page: Page) {
    this.searchInput = page.getByRole('searchbox', { name: 'Search templates' });
    this.viewport = page.locator('cdk-virtual-scroll-viewport.job-template-list__viewport');
    this.renderedRows = page.locator('.job-template-list__item');
    this.promptModeButton = page.getByRole('radio', { name: 'Prompt' });
    this.jsonModeButton = page.getByRole('radio', { name: 'JSON' });
    this.titleInput = page.getByRole('textbox', { name: 'Title' });
  }

  async goto(path = '/jobs/editor'): Promise<void> {
    await this.page.goto(path);
  }

  async filterSelect(label: string): Promise<Locator> {
    return this.page.getByRole('combobox', { name: new RegExp(`^${label}\\b`) });
  }

  async setFilter(label: string, value: string): Promise<void> {
    const select = await this.filterSelect(label);
    await select.selectOption(value);
  }

  async editorText(): Promise<string> {
    const monaco = this.page.locator('app-job-monaco-editor .monaco-editor');
    if (await monaco.isVisible().catch(() => false)) {
      return (await this.page.locator('app-job-monaco-editor .view-lines').innerText()).replace(/\u00a0/g, ' ');
    }
    return this.page.locator('app-job-monaco-editor textarea').inputValue();
  }

  async expectNoHorizontalOverflow(): Promise<void> {
    const overflow = await this.page.evaluate(
      () => document.documentElement.scrollWidth > window.innerWidth + 1,
    );
    expect(overflow).toBe(false);
  }
}
