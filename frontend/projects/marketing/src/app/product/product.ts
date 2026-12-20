import { ChangeDetectionStrategy, Component } from '@angular/core';
import { SectionHead } from '@tutti/components';
import { AppShot } from '../app-shot/app-shot';
import { CALLOUTS } from '../content';

/** Product: the Factory screen with three numbered callouts under it. */
@Component({
  selector: 'app-product',
  templateUrl: './product.html',
  styleUrl: './product.scss',
  imports: [SectionHead, AppShot],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Product {
  protected readonly callouts = CALLOUTS;
}
