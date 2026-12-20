import { ChangeDetectionStrategy, Component } from '@angular/core';
import { InstallCommand } from '@tutti/components';
import { FACTS, SITE } from '../content';

/** Developers: always dark; the install command and the protocol's facts. */
@Component({
  selector: 'app-developers',
  templateUrl: './developers.html',
  styleUrl: './developers.scss',
  imports: [InstallCommand],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Developers {
  protected readonly site = SITE;
  protected readonly facts = FACTS;
}
