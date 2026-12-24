import { createHash } from 'node:crypto';
import { defineConfig, devices } from '@playwright/test';

// Viewport tests (L2-055): the real app in Chromium, served by `ng serve`, with the API stubbed per test.
// The port comes from this checkout's path, so two checkouts testing at once never share a server.
const port = 4300 + (createHash('sha1').update(__dirname).digest().readUInt16BE(0) % 600);

export default defineConfig({
  testDir: 'e2e',
  fullyParallel: true,
  forbidOnly: !!process.env['CI'],
  reporter: 'list',
  // Reduced motion: boxes are measured at rest, not part-way through an opening animation.
  use: {
    baseURL: `http://localhost:${port}`,
    ...devices['Desktop Chrome'],
    contextOptions: { reducedMotion: 'reduce' },
    // A service worker would sit between a page and its API stubs; the PWA tests allow it for themselves (L2-266).
    serviceWorkers: 'block',
  },
  webServer: {
    command: `npx ng serve tutti --port ${port}`,
    url: `http://localhost:${port}`,
    reuseExistingServer: false,
    timeout: 180_000,
    stdout: 'ignore',
  },
});
