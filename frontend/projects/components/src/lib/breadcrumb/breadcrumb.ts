import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';

/** One step of the trail. The last item is the current page and is not linked. */
export interface BreadcrumbItem {
  readonly label: string;
  readonly href?: string;
}

/** A click on an ancestor; call event.preventDefault() to route in the app. */
export interface BreadcrumbNavigateEvent {
  readonly item: BreadcrumbItem;
  readonly event: MouseEvent;
}

/**
 * Breadcrumb (APG pattern): `<nav aria-label="Breadcrumb">` with an ordered
 * list; ancestors link back up, the last item is aria-current="page".
 * Under 768 px only the parent shows, with a back arrow.
 */
@Component({
  selector: 'tutti-breadcrumb',
  templateUrl: './breadcrumb.html',
  styleUrl: './breadcrumb.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Breadcrumb {
  readonly items = input.required<readonly BreadcrumbItem[]>();
  readonly label = input('Breadcrumb');

  readonly navigate = output<BreadcrumbNavigateEvent>();

  protected readonly lastIndex = computed(() => this.items().length - 1);
}
