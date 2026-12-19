import { ACTIONS_ICONS } from './actions';
import { CORE_ICONS } from './core';
import { DATA_ICONS } from './data';
import { FEEDBACK_ICONS } from './feedback';
import { FORMS_ICONS } from './forms';
import { NAVIGATION_ICONS } from './navigation';
import type { IconShape } from './shape';

/** Every icon the library draws. Each component group keeps its icons in its own file. */
export const ICONS = {
  ...CORE_ICONS,
  ...ACTIONS_ICONS,
  ...FORMS_ICONS,
  ...FEEDBACK_ICONS,
  ...NAVIGATION_ICONS,
  ...DATA_ICONS,
} satisfies Record<string, readonly IconShape[]>;

export type IconName = keyof typeof ICONS;
