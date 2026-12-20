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
  'chevron-left': [{ path: 'm15 18-6-6 6-6' }],
  'chevron-right': [{ path: 'm9 18 6-6-6-6' }],
  'key-round': [
    {
      path: 'M2.586 17.414A2 2 0 0 0 2 18.828V21a1 1 0 0 0 1 1h3a1 1 0 0 0 1-1v-1a1 1 0 0 1 1-1h1a1 1 0 0 0 1-1v-1a1 1 0 0 1 1-1h.172a2 2 0 0 0 1.414-.586l.814-.814a6.5 6.5 0 1 0-4-4z',
    },
    { circle: [16.5, 7.5, 0.5] },
  ],
} satisfies Record<string, readonly IconShape[]>;
