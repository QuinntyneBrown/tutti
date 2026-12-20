// The pictures this film shows, from the HTML mocks in docs/mocks (dark theme).
export default async ({ page, open, save }) => {
  const dark = () => page.evaluate(() => { document.documentElement.dataset.theme = 'dark'; document.querySelector('.mock-bar')?.remove(); });
  for (const [name, rel] of [
    ['welcome', 'docs/mocks/pages/welcome/default.html'],
    ['join', 'docs/mocks/dialogs/join-factory/default.html'],
    ['invalid', 'docs/mocks/dialogs/join-factory/invalid.html'],
    ['alone', 'docs/mocks/pages/factory/alone.html'],
    ['factory', 'docs/mocks/pages/factory/default.html'],
  ]) { await open(rel); await dark(); await save(name); }
};
