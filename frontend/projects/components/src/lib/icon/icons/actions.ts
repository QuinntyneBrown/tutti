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
} satisfies Record<string, readonly IconShape[]>;
