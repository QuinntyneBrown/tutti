import type { IconShape } from './shape';

/** Icons added with the feedback components. Add Lucide icons here, keyed by their Lucide name. */
export const FEEDBACK_ICONS = {
  // Tone icons of toasts, banners, alerts and inline messages (MP ui.tsx TONE_ICON).
  info: [{ circle: [12, 12, 10] }, { path: 'M12 16v-4' }, { path: 'M12 8h.01' }],
  'circle-check': [{ circle: [12, 12, 10] }, { path: 'm9 12 2 2 4-4' }],
  'triangle-alert': [
    { path: 'm21.73 18-8-14a2 2 0 0 0-3.48 0l-8 14A2 2 0 0 0 4 21h16a2 2 0 0 0 1.73-3' },
    { path: 'M12 9v4' },
    { path: 'M12 17h.01' },
  ],
  'circle-x': [{ circle: [12, 12, 10] }, { path: 'm15 9-6 6' }, { path: 'm9 9 6 6' }],
  // A callback waiting to try again (MP CallbackLabel, L2-074).
  clock: [{ circle: [12, 12, 10] }, { path: 'M12 6v6l4 2' }],
  pause: [{ path: 'M6 4h3v16H6zM15 4h3v16h-3z' }],
  // Run statuses (MP Workflows page): Queued, Needs review, Cancelled.
  hourglass: [
    { path: 'M5 22h14' },
    { path: 'M5 2h14' },
    { path: 'M17 22v-4.172a2 2 0 0 0-.586-1.414L12 12l-4.414 4.414A2 2 0 0 0 7 17.828V22' },
    { path: 'M7 2v4.172a2 2 0 0 0 .586 1.414L12 12l4.414-4.414A2 2 0 0 0 17 6.172V2' },
  ],
  'list-checks': [{ path: 'M13 5h8' }, { path: 'M13 12h8' }, { path: 'M13 19h8' }, { path: 'm3 17 2 2 4-4' }, { path: 'm3 7 2 2 4-4' }],
  ban: [{ circle: [12, 12, 10] }, { path: 'M4.929 4.929 19.07 19.071' }],
  mail: [{ path: 'M3 5h18v14H3zM3 6l9 7 9-7' }],
  // Close and dismiss.
  x: [{ path: 'M18 6 6 18' }, { path: 'm6 6 12 12' }],
  // Output log: Jump to latest.
  'arrow-down': [{ path: 'M12 5v14' }, { path: 'm19 12-7 7-7-7' }],
  // Sorted column, smallest first.
  'arrow-up': [{ path: 'm5 12 7-7 7 7' }, { path: 'M12 19V5' }],
  // Menu trigger: More actions.
  ellipsis: [{ circle: [12, 12, 1] }, { circle: [19, 12, 1] }, { circle: [5, 12, 1] }],
  // Error page and empty state recovery: Try again, Reload.
  'refresh-cw': [
    { path: 'M3 12a9 9 0 0 1 9-9 9.75 9.75 0 0 1 6.74 2.74L21 8' },
    { path: 'M21 3v5h-5' },
    { path: 'M21 12a9 9 0 0 1-9 9 9.75 9.75 0 0 1-6.74-2.74L3 16' },
    { path: 'M8 16H3v5' },
  ],
} satisfies Record<string, readonly IconShape[]>;
