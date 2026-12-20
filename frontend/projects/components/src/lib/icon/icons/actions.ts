import type { IconShape } from './shape';

/** Icons added with the actions components. Add Lucide icons here, keyed by their Lucide name. */
export const ACTIONS_ICONS = {
  // The trailing arrow of a text action ("Join →").
  'arrow-right': [{ path: 'M5 12h14' }, { path: 'm12 5 7 7-7 7' }],
  // Leave factory (MP SettingsDrawer).
  'log-out': [{ path: 'm16 17 5-5-5-5' }, { path: 'M21 12H9' }, { path: 'M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4' }],
  // Cancel job (MP JobDetailDrawer).
  square: [{ rect: [3, 3, 18, 18, 2] }],
} satisfies Record<string, readonly IconShape[]>;
