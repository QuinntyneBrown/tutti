import {
  ChangeDetectionStrategy,
  Component,
  booleanAttribute,
  input,
  output,
} from '@angular/core';
import { Icon, type IconName } from '../icon/icon';

/** One page link in the sidebar. */
export interface SidebarLink {
  readonly label: string;
  readonly href: string;
  readonly icon?: IconName;
  /** Marks the link aria-current="page". */
  readonly current?: boolean;
  /** A count badge after the label. */
  readonly count?: number | null;
  /** The badge's accessible name, e.g. "3 new"; the bare number otherwise. */
  readonly countLabel?: string;
}

/** A titled group of sidebar links. */
export interface SidebarGroup {
  readonly label: string;
  readonly links: readonly SidebarLink[];
}

/** A click on a sidebar link; call event.preventDefault() to route in the app. */
export interface SidebarNavigateEvent {
  readonly link: SidebarLink;
  readonly event: MouseEvent;
}

/**
 * Sidebar navigation: grouped page links in a `<nav aria-label="Main">`.
 * A sticky column from 992 px; under that it shows only when `open`
 * (in a drawer opened from the top bar's menu button).
 */
@Component({
  selector: 'tutti-sidebar-navigation',
  templateUrl: './sidebar-navigation.html',
  styleUrl: './sidebar-navigation.scss',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SidebarNavigation {
  readonly groups = input.required<readonly SidebarGroup[]>();
  readonly label = input('Main');
  readonly open = input(false, { transform: booleanAttribute });

  readonly navigate = output<SidebarNavigateEvent>();
}
