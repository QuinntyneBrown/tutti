import type { IconShape } from './shape';

/** Icons added with the actions components. Add Lucide icons here, keyed by their Lucide name. */
export const ACTIONS_ICONS = {
  // The trailing arrow of a text action ("Join →").
  'arrow-right': [{ path: 'M5 12h14' }, { path: 'm12 5 7 7-7 7' }],
} satisfies Record<string, readonly IconShape[]>;
