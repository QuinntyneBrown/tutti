// The pictures this film shows, from the HTML mocks in docs/mocks (dark theme).
export default async ({ page, open, save }) => {
  const dark = () => page.evaluate(() => { document.documentElement.dataset.theme = 'dark'; document.querySelector('.mock-bar')?.remove(); });
  for (const [name, rel] of [
    ['settings', 'docs/mocks/dialogs/node-settings/default.html'],
    ['consent', 'docs/mocks/dialogs/accept-jobs/default.html'],
    ['factory', 'docs/mocks/pages/factory/default.html'],
  ]) { await open(rel); await dark(); await save(name); }
};
