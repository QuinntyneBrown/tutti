import { ChangeDetectionStrategy, Component } from '@angular/core';
import { Icon, SectionHead } from '@tutti/components';
import { COMPARE } from '../content';

/** Why tutti: Tutti compared with a hosted build farm. */
@Component({
  selector: 'app-why',
  templateUrl: './why.html',
  styleUrl: './why.scss',
  imports: [Icon, SectionHead],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Why {
  protected readonly rows = COMPARE;
}
