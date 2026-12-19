import type { IconName } from '../icon/icon';

/** The four message tones of the feedback components; info is the default. */
export type FeedbackTone = 'info' | 'success' | 'warning' | 'danger';

/** The tone icon of each tone (Magic Patterns ui.tsx TONE_ICON). */
export const TONE_ICON: Record<FeedbackTone, IconName> = {
  info: 'info',
  success: 'circle-check',
  warning: 'triangle-alert',
  danger: 'circle-x',
};
