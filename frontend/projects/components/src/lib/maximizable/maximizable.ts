import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  effect,
  inject,
  signal,
  untracked,
} from '@angular/core';
import { DOCUMENT } from '@angular/common';
import { trapTab } from '../dialog/focus';
import { OpenDialogs } from '../dialog/open-dialogs';
import { FullScreenService } from '../full-screen/full-screen.service';

/**
 * A panel that can cover the window (L2-292), such as the workflow graph:
 * `<section tuttiMaximizable #graph="tuttiMaximizable" aria-label="…">` with a button that calls
 * `graph.toggle()`. It stays the same element, so its content, focus and state are kept. The
 * document goes full screen too where the browser allows it, rather than the element, so that
 * dialogs and toasts stay visible.
 */
@Component({
  selector: 'section[tuttiMaximizable]',
  exportAs: 'tuttiMaximizable',
  templateUrl: './maximizable.html',
  styleUrl: './maximizable.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'maximizable',
    '[class.maximizable--on]': 'maximized()',
    '[attr.role]': "maximized() ? 'dialog' : null",
    '[attr.aria-modal]': "maximized() ? 'true' : null",
    '[attr.tabindex]': 'maximized() ? -1 : null',
    '(keydown.tab)': 'keepFocus($event)',
    '(keydown.shift.tab)': 'keepFocus($event)',
    '(document:keydown.escape)': 'escape($event)',
  },
})
export class Maximizable {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly root = inject(DOCUMENT).documentElement;
  private readonly injector = inject(Injector);
  private readonly screen = inject(FullScreenService);
  private readonly dialogs = inject(OpenDialogs);
  private readonly state = signal(false);
  private startedFullScreen = false;
  private scrollTop = 0;

  readonly maximized = this.state.asReadonly();

  constructor() {
    let wasActive = false;
    effect(() => {
      const active = this.screen.active();
      // Escape or a browser control ended full screen.
      if (wasActive && !active) untracked(() => this.restore());
      wasActive = active;
    });
    inject(DestroyRef).onDestroy(() => this.end());
  }

  toggle(): void {
    if (this.state()) this.restore();
    else void this.maximize();
  }

  private async maximize(): Promise<void> {
    this.scrollTop = this.root.scrollTop;
    this.root.style.overflow = 'hidden';
    this.state.set(true);
    if (!(await this.screen.enter())) return;
    // The panel can be restored or gone before the browser answers.
    if (this.state()) this.startedFullScreen = true;
    else await this.screen.leave();
  }

  private restore(): void {
    if (!this.state()) return;
    this.end();
    // The page got shorter while the panel was out of it.
    afterNextRender(() => (this.root.scrollTop = this.scrollTop), { injector: this.injector });
  }

  private end(): void {
    if (!this.state()) return;
    this.state.set(false);
    this.root.style.overflow = '';
    if (this.startedFullScreen) void this.screen.leave();
    this.startedFullScreen = false;
  }

  protected keepFocus(event: Event): void {
    if (this.state()) trapTab(event as KeyboardEvent, this.host.nativeElement);
  }

  protected escape(event: Event): void {
    if (!this.state() || event.defaultPrevented || this.dialogs.any()) return;
    event.preventDefault();
    this.restore();
  }
}
