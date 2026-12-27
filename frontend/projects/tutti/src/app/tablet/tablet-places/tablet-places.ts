import { ChangeDetectionStrategy, Component, DOCUMENT, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterOutlet } from '@angular/router';
import { TouchLayout, type TouchPlace, type TouchPlaceEvent } from '@tutti/components';
import { filter } from 'rxjs';
import { TabletMode } from '../../core/tablet-mode';
import { TabletActions } from '../tablet-actions/tablet-actions';
import { TabletWork } from '../tablet-work';

const PLACES: readonly TouchPlace[] = [
  { label: 'Now', href: '/tablet', icon: 'house' },
  { label: 'Jobs', href: '/tablet/jobs', icon: 'list-checks' },
  { label: 'New job', href: '/tablet/new', icon: 'plus', primary: true },
  { label: 'Workflows', href: '/tablet/workflows', icon: 'workflow' },
  { label: 'Setup', href: '/tablet/setup', icon: 'settings' },
];
const pathOf = (url: string) => url.split(/[?#]/, 1)[0];

/** The five places of tablet mode beside the page that is open (L2-297 AC5). */
@Component({
  selector: 'app-tablet-places',
  imports: [RouterOutlet, TabletActions, TouchLayout],
  templateUrl: './tablet-places.html',
  styleUrl: './tablet-places.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TabletPlaces {
  private readonly router = inject(Router);
  private readonly document = inject(DOCUMENT);
  private readonly work = inject(TabletWork);
  protected readonly side = inject(TabletMode).side;
  private readonly path = signal(pathOf(this.router.url));
  protected readonly places = computed(() =>
    PLACES.map((place) => ({
      ...place,
      current: place.href === '/tablet' ? this.path() === place.href : this.path().startsWith(place.href),
      ...(place.href === '/tablet' && { count: this.work.needsYou().length }),
    })),
  );

  constructor() {
    this.router.events
      .pipe(filter((event) => event instanceof NavigationEnd), takeUntilDestroyed())
      .subscribe((event) => {
        const path = pathOf(event.urlAfterRedirects);
        if (path === this.path()) return;
        this.path.set(path);
        // Another page starts at its top, and the keyboard and screen readers start there too.
        const main = this.document.getElementById('main');
        main?.scrollTo?.(0, 0);
        main?.focus({ preventScroll: true });
      });
  }

  protected open({ place, event }: TouchPlaceEvent): void {
    if (event.button || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
    event.preventDefault();
    void this.router.navigateByUrl(place.href);
  }
}
