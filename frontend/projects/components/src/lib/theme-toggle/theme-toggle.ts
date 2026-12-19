import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { Icon } from '../icon/icon';
import { IconButton } from '../icon-button/icon-button';
import { ThemeService } from '../theme/theme.service';

/** The header's theme toggle: a sun in dark, a moon in light (Magic Patterns Factory header). */
@Component({
  selector: 'tutti-theme-toggle',
  templateUrl: './theme-toggle.html',
  styleUrl: './theme-toggle.scss',
  imports: [IconButton, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ThemeToggle {
  private readonly themes = inject(ThemeService);

  protected readonly dark = computed(() => this.themes.theme() === 'dark');
  protected readonly label = computed(() =>
    this.dark() ? 'Switch to light theme' : 'Switch to dark theme',
  );

  protected toggle(): void {
    this.themes.toggle();
  }
}
