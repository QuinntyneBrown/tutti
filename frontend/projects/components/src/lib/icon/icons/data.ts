import type { IconShape } from './shape';

/** Icons added with the data components. Add Lucide icons here, keyed by their Lucide name. */
export const DATA_ICONS = {
  'git-branch': [
    { path: 'M6 3v12' },
    { circle: [18, 6, 3] },
    { circle: [6, 18, 3] },
    { path: 'M18 9a9 9 0 0 1-9 9' },
  ],
} satisfies Record<string, readonly IconShape[]>;
