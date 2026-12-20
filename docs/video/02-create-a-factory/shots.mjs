// The pictures this film shows, from the HTML mocks in docs/mocks (dark theme).
export default async ({ page, open, save }) => {
  const dark = () => page.evaluate(() => { document.documentElement.dataset.theme = 'dark'; document.querySelector('.mock-bar')?.remove(); });
  for (const [name, rel] of [
    ['welcome', 'docs/mocks/pages/welcome/default.html'],
    ['create', 'docs/mocks/dialogs/create-factory/default.html'],
    ['invalid', 'docs/mocks/dialogs/create-factory/invalid.html'],
    ['settings', 'docs/mocks/dialogs/node-settings/default.html'],
  ]) { await open(rel); await dark(); await save(name); }
};
