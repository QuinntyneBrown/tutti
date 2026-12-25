import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { Button } from '@tutti/components';

export interface AccessRow {
  readonly name: string;
  readonly detail: string;
}

let nextId = 0;

/** One kind of thing that jobs may use, with a row for each (L2-288). */
@Component({
  selector: 'app-access-panel',
  imports: [Button],
  templateUrl: './access-panel.html',
  styleUrl: './access-panel.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AccessPanel {
  readonly heading = input.required<string>();
  readonly empty = input.required<string>();
  readonly addLabel = input.required<string>();
  readonly rows = input.required<readonly AccessRow[]>();
  readonly add = output<void>();
  readonly edit = output<string>();
  protected readonly id = `access-panel-${nextId++}`;
}
