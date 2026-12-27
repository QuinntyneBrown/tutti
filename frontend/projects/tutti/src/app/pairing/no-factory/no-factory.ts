import { ChangeDetectionStrategy, Component, DOCUMENT, inject } from '@angular/core';
import { Button, ErrorPage } from '@tutti/components';

/** On a paired tablet whose computer is in no factory (L2-297 AC7): the owner makes or joins one on the computer. */
@Component({
  selector: 'app-no-factory',
  imports: [Button, ErrorPage],
  templateUrl: './no-factory.html',
  styleUrl: './no-factory.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NoFactory {
  private readonly document = inject(DOCUMENT);

  constructor() {
    this.document.documentElement.dataset['density'] = 'tablet';
  }

  protected again(): void {
    this.document.location.reload();
  }
}
