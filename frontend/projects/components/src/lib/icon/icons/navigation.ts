import type { IconShape } from './shape';

/** Icons added with the navigation components. Add Lucide icons here, keyed by their Lucide name. */
export const NAVIGATION_ICONS = {
  'arrow-right': [{ path: 'M5 12h14' }, { path: 'm12 5 7 7-7 7' }],
  // Back to the factory (MP SettingsShell).
  'arrow-left': [{ path: 'm12 19-7-7 7-7' }, { path: 'M19 12H5' }],
  // Clients & network, and the Clients section (MP SettingsShell, Factory header).
  plug: [{ path: 'M12 22v-5' }, { path: 'M9 8V2' }, { path: 'M15 8V2' }, { path: 'M18 8v5a4 4 0 0 1-4 4h-4a4 4 0 0 1-4-4V8Z' }],
  // The Network section (MP SettingsShell).
  network: [
    { rect: [16, 16, 6, 6, 1] },
    { rect: [2, 16, 6, 6, 1] },
    { rect: [9, 2, 6, 6, 1] },
    { path: 'M5 16v-3a1 1 0 0 1 1-1h12a1 1 0 0 1 1 1v3' },
    { path: 'M12 12V8' },
  ],
  // The Network section's Who can connect (MP Settings Network): home network, internet, refused.
  house: [
    { path: 'M15 21v-8a1 1 0 0 0-1-1h-4a1 1 0 0 0-1 1v8' },
    { path: 'M3 10a2 2 0 0 1 .709-1.528l7-5.999a2 2 0 0 1 2.582 0l7 5.999A2 2 0 0 1 21 10v9a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z' },
  ],
  globe: [{ circle: [12, 12, 10] }, { path: 'M12 2a14.5 14.5 0 0 0 0 20 14.5 14.5 0 0 0 0-20' }, { path: 'M2 12h20' }],
  lock: [{ rect: [3, 11, 18, 11, 2] }, { path: 'M7 11V7a5 5 0 0 1 10 0v4' }],
  'chevron-up': [{ path: 'm18 15-6-6-6 6' }],
  'chevron-down': [{ path: 'm6 9 6 6 6-6' }],
  'grip-vertical': [
    { circle: [9, 5, 1] }, { circle: [15, 5, 1] },
    { circle: [9, 12, 1] }, { circle: [15, 12, 1] },
    { circle: [9, 19, 1] }, { circle: [15, 19, 1] },
  ],
  'chevron-left': [{ path: 'm15 18-6-6 6-6' }],
  'chevron-right': [{ path: 'm9 18 6-6-6-6' }],
  'key-round': [
    {
      path: 'M2.586 17.414A2 2 0 0 0 2 18.828V21a1 1 0 0 0 1 1h3a1 1 0 0 0 1-1v-1a1 1 0 0 1 1-1h1a1 1 0 0 0 1-1v-1a1 1 0 0 1 1-1h.172a2 2 0 0 0 1.414-.586l.814-.814a6.5 6.5 0 1 0-4-4z',
    },
    { circle: [16.5, 7.5, 0.5] },
  ],
} satisfies Record<string, readonly IconShape[]>;
