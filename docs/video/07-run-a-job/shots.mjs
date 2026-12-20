// The pictures this film shows, from the HTML mocks in docs/mocks (dark theme).
export default async ({ page, open, save }) => {
  const dark = () => page.evaluate(() => { document.documentElement.dataset.theme = 'dark'; document.querySelector('.mock-bar')?.remove(); });
  for (const [name, rel] of [
    ['newjob', 'docs/mocks/dialogs/new-job/default.html'],
    ['factory', 'docs/mocks/pages/factory/default.html'],
    ['succeeded', 'docs/mocks/dialogs/job-detail/succeeded.html'],
  ]) { await open(rel); await dark(); await save(name); }
};
