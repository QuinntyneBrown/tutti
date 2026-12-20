// The pictures this film shows: the Factory page from the HTML mocks (docs/mocks/pages/factory),
// which match the Magic Patterns design the Angular app implements, in the dark theme.
const panel = (page) => page.locator('section[aria-labelledby="network-title"]');

export default async ({ page, open, save }) => {
  const dark = () => page.evaluate(() => { document.documentElement.dataset.theme = 'dark'; document.querySelector('.mock-bar')?.remove(); });
  await open('docs/mocks/pages/factory/default.html');
  await dark();
  await save('factory');
  await save('computers', panel(page));
  await open('docs/mocks/pages/factory/edge.html');
  await dark();
  await save('computers-edge', panel(page));
};
