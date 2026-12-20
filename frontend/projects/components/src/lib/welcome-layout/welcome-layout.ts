import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Mark } from '../mark/mark';

/**
 * The welcome page body (MP Welcome screen, L2-035), on a native element, usually
 * `<main tutti-welcome-layout id="main" tabindex="-1">`: a centred 56rem column with the
 * 56px mark, the page heading (h1, 30px then 36px from 640 px), the muted lead, then the
 * projected content 40px below and apart (choice cards, factories on this network).
 */
@Component({
  selector: '[tutti-welcome-layout]',
  templateUrl: './welcome-layout.html',
  styleUrl: './welcome-layout.scss',
  imports: [Mark],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'welcome' },
})
export class WelcomeLayout {
  readonly heading = input.required<string>();
  readonly lead = input('');
}
