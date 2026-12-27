import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, inject } from '@angular/core';
import { Router, RouterOutlet } from '@angular/router';
import { TABLET_FULL_SCREEN } from '@tutti/components';
import { NodeInfoStore } from '../../core/node-info';
import { PeersStore } from '../../core/peers-store';
import { TabletMode } from '../../core/tablet-mode';
import { TabletWork } from '../tablet-work';

/** Tablet mode while one of its pages is open (L2-297): it turns the large sizes on and keeps the counts fresh. */
@Component({
  selector: 'app-tablet-shell',
  imports: [RouterOutlet],
  providers: [{ provide: TABLET_FULL_SCREEN, useValue: true }],
  templateUrl: './tablet-shell.html',
  styleUrl: './tablet-shell.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TabletShell {
  constructor() {
    const mode = inject(TabletMode);
    const work = inject(TabletWork);
    const router = inject(Router);
    const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    mode.enter();
    work.start();
    inject(PeersStore).load();
    inject(NodeInfoStore).load();

    // Parts of the standard pages link to /jobs/:id and /workflows/:id. Those have a page here too.
    const stay = (event: MouseEvent) => {
      if (event.button || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
      const link = (event.target as Element).closest('a[href]');
      const path = link?.getAttribute('href') ?? '';
      if (!/^\/(jobs|workflows)\/(?!new\b)[^/?#]+$/.test(path)) return;
      event.preventDefault();
      event.stopPropagation();
      void router.navigateByUrl('/tablet' + path);
    };
    host.addEventListener('click', stay, true);
    inject(DestroyRef).onDestroy(() => {
      host.removeEventListener('click', stay, true);
      mode.active.set(false);
      work.stop();
    });
  }
}
