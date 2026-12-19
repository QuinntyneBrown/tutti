import { ChangeDetectionStrategy, Component } from '@angular/core';

/** The Tutti mark and wordmark, drawn in SVG so they follow the theme. */
@Component({
  selector: 'app-brand-lockup',
  templateUrl: './brand-lockup.html',
  styleUrl: './brand-lockup.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BrandLockup {}
