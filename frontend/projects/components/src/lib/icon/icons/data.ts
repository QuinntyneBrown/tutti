import type { IconShape } from './shape';

/** Icons added with the data components. Add Lucide icons here, keyed by their Lucide name. */
export const DATA_ICONS = {
  'git-branch': [
    { path: 'M6 3v12' },
    { circle: [18, 6, 3] },
    { circle: [6, 18, 3] },
    { path: 'M18 9a9 9 0 0 1-9 9' },
  ],
  // Who sent a job (L2-063): a command-line client, or a web app.
  terminal: [{ path: 'm4 17 6-6-6-6' }, { path: 'M12 19h8' }],
  'app-window': [{ rect: [2, 4, 20, 16, 2] }, { path: 'M10 4v4' }, { path: 'M2 8h20' }, { path: 'M6 4v4' }],
} satisfies Record<string, readonly IconShape[]>;
