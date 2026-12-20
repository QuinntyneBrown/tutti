import { ChangeDetectionStrategy, Component } from '@angular/core';
import { SectionHead } from '@tutti/components';
import { STEPS } from '../content';

/** How it works: three numbered steps, ruled apart from 768 px. */
@Component({
  selector: 'app-how-it-works',
  templateUrl: './how-it-works.html',
  styleUrl: './how-it-works.scss',
  imports: [SectionHead],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HowItWorks {
  protected readonly steps = STEPS;
}
