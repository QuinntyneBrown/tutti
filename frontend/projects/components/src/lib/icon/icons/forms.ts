import type { IconShape } from './shape';

/** Icons added with the forms components. Add Lucide icons here, keyed by their Lucide name. */
export const FORMS_ICONS = {
  // Field error, tag removal and the job search.
  'circle-x': [{ circle: [12, 12, 10] }, { path: 'm15 9-6 6' }, { path: 'm9 9 6 6' }],
  x: [{ path: 'M18 6 6 18' }, { path: 'm6 6 12 12' }],
  search: [{ circle: [11, 11, 8] }, { path: 'm21 21-4.3-4.3' }],
  // Consent list (accept jobs).
  'user-round': [{ circle: [12, 8, 5] }, { path: 'M20 21a8 8 0 0 0-16 0' }],
  'folder-lock': [
    { rect: [14, 17, 8, 5, 1] },
    {
      path: 'M10 20H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h3.9a2 2 0 0 1 1.69.9l.81 1.2a2 2 0 0 0 1.67.9H20a2 2 0 0 1 2 2v2.5',
    },
    { path: 'M20 17v-2a2 2 0 1 0-4 0v2' },
  ],
  'key-round': [
    {
      path: 'M2.586 17.414A2 2 0 0 0 2 18.828V21a1 1 0 0 0 1 1h3a1 1 0 0 0 1-1v-1a1 1 0 0 1 1-1h1a1 1 0 0 0 1-1v-1a1 1 0 0 1 1-1h.172a2 2 0 0 0 1.414-.586l.814-.814a6.5 6.5 0 1 0-4-4z',
    },
    { circle: [16.5, 7.5, 0.5] },
  ],
  // Settings drawer: agent check and join code.
  'circle-check': [{ circle: [12, 12, 10] }, { path: 'm9 12 2 2 4-4' }],
  'refresh-cw': [
    { path: 'M3 12a9 9 0 0 1 9-9 9.75 9.75 0 0 1 6.74 2.74L21 8' },
    { path: 'M21 3v5h-5' },
    { path: 'M21 12a9 9 0 0 1-9 9 9.75 9.75 0 0 1-6.74-2.74L3 16' },
    { path: 'M8 16H3v5' },
  ],
  eye: [
    {
      path: 'M2.062 12.348a1 1 0 0 1 0-.696 10.75 10.75 0 0 1 19.876 0 1 1 0 0 1 0 .696 10.75 10.75 0 0 1-19.876 0',
    },
    { circle: [12, 12, 3] },
  ],
  copy: [
    { rect: [8, 8, 14, 14, 2] },
    { path: 'M4 16c-1.1 0-2-.9-2-2V4c0-1.1.9-2 2-2h10c1.1 0 2 .9 2 2' },
  ],
} satisfies Record<string, readonly IconShape[]>;
