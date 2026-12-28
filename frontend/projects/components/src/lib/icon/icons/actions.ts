import type { IconShape } from './shape';

/** Icons added with the actions components. Add Lucide icons here, keyed by their Lucide name. */
export const ACTIONS_ICONS = {
  // Guided workflows and on-device assistance.
  sparkles: [{ path: 'M12 3l2.4 6.6L21 12l-6.6 2.4L12 21l-2.4-6.6L3 12l6.6-2.4Z' }, { path: 'M5 2v5M2.5 4.5h5M19 17v4M17 19h4' }],
  // The trailing arrow of a text action ("Join →").
  'arrow-right': [{ path: 'M5 12h14' }, { path: 'm12 5 7 7-7 7' }],
  // Leave factory (MP SettingsDrawer).
  'log-out': [{ path: 'm16 17 5-5-5-5' }, { path: 'M21 12H9' }, { path: 'M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4' }],
  // Copied (MP CopyButton).
  check: [{ path: 'M20 6 9 17l-5-5' }],
  // Cancel job (MP JobDetailDrawer).
  square: [{ rect: [3, 3, 18, 18, 2] }],
  // Retry (MP JobDetailDrawer).
  'rotate-ccw': [{ path: 'M3 12a9 9 0 1 0 9-9 9.75 9.75 0 0 0-6.74 2.74L3 8' }, { path: 'M3 3v5h5' }],
  // File transfers in Workflows, Jobs and Settings.
  upload: [{ path: 'M12 15V3' }, { path: 'M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4' }, { path: 'm7 8 5-5 5 5' }],
  download: [{ path: 'M12 15V3' }, { path: 'M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4' }, { path: 'm7 10 5 5 5-5' }],
  // Speak and Read aloud (MP Tablet mode).
  mic: [{ path: 'M12 19v3' }, { path: 'M19 10v2a7 7 0 0 1-14 0v-2' }, { rect: [9, 2, 6, 13, 3] }],
  'volume-2': [
    { path: 'M11 4.702a.705.705 0 0 0-1.203-.498L6.413 7.587A1.4 1.4 0 0 1 5.416 8H3a1 1 0 0 0-1 1v6a1 1 0 0 0 1 1h2.416a1.4 1.4 0 0 1 .997.413l3.383 3.384A.705.705 0 0 0 11 19.298z' },
    { path: 'M16 9a5 5 0 0 1 0 6' },
    { path: 'M19.364 18.364a9 9 0 0 0 0-12.728' },
  ],
  // Tablet mode and computers.
  tablet: [{ rect: [4, 2, 16, 20, 2] }, { path: 'M12 18h.01' }],
  monitor: [{ rect: [2, 3, 20, 14, 2] }, { path: 'M8 21h8' }, { path: 'M12 17v4' }],
  // Open a terminal (MP Tablet mode).
  'square-terminal': [{ path: 'm7 11 2-2-2-2' }, { path: 'M11 13h4' }, { rect: [3, 3, 18, 18, 2] }],
} satisfies Record<string, readonly IconShape[]>;
