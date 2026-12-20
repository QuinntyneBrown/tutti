import { ChangeDetectionStrategy, Component } from '@angular/core';
import { Button, HeroRing, Icon } from '@tutti/components';
import { SITE } from '../content';

/** Hero: the headline, lead and calls to action beside the live network ring. */
@Component({
  selector: 'app-hero',
  templateUrl: './hero.html',
  styleUrl: './hero.scss',
  imports: [Button, HeroRing, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Hero {
  protected readonly site = SITE;
}
