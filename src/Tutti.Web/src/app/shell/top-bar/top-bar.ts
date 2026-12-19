import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { BrandLockup } from '../brand-lockup/brand-lockup';
import { Theme } from '../../core/theme';

/** The factory page's top bar, after the Magic Patterns Factory screen. */
@Component({
  selector: 'app-top-bar',
  imports: [BrandLockup],
  templateUrl: './top-bar.html',
  styleUrl: './top-bar.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TopBar {
  protected readonly theme = inject(Theme);
  readonly title = input<string | null>(null);
  readonly network = input<string | null>(null);
  readonly sync = input<'ok' | 'warning'>('warning');
  readonly syncText = input('this computer only');
  readonly newJob = output<void>();
  readonly settings = output<void>();

  protected readonly themeLabel = computed(() =>
    this.theme.current() === 'dark' ? 'Switch to light theme' : 'Switch to dark theme',
  );
}
