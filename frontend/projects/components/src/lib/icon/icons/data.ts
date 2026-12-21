import type { IconShape } from './shape';

/** Icons added with the data components. Add Lucide icons here, keyed by their Lucide name. */
export const DATA_ICONS = {
  'file-text': [
    { path: 'M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8Z' },
    { path: 'M14 2v6h6M8 13h8M8 17h5M8 9h2' },
  ],
  workflow: [{ rect: [3, 3, 8, 8, 2] }, { path: 'M7 11v4a2 2 0 0 0 2 2h4' }, { rect: [13, 13, 8, 8, 2] }],
  play: [{ path: 'M5 4v16l15-8Z' }],
  'trash-2': [{ path: 'M3 6h18M9 6V4h6v2M5 6l1 15h12l1-15M10 10v7M14 10v7' }],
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
