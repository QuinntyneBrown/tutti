import { ChangeDetectionStrategy, Component } from '@angular/core';
import { Button, Icon, Mark, PlaceholderTag } from '@tutti/components';
import { SITE } from '../content';

/** Closing call to action: "bring everyone." */
@Component({
  selector: 'app-get-started',
  templateUrl: './get-started.html',
  styleUrl: './get-started.scss',
  imports: [Button, Icon, Mark, PlaceholderTag],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GetStarted {
  protected readonly site = SITE;
}
