import { ChangeDetectionStrategy, Component, booleanAttribute, input } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { Icon } from '../icon/icon';

/**
 * One term and value of a `dl[tutti-description-list]`, on a `<div>` (valid inside `<dl>`) that
 * leaves the layout to the list's grid. The value is projected. `mono` sets machine values in
 * 13px JetBrains Mono; `branch` puts a git-branch icon before the value. Styled by the list.
 */
@Component({
  selector: 'div[tutti-fact]',
  templateUrl: './fact.html',
  styleUrl: './fact.scss',
  imports: [Icon, NgTemplateOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Fact {
  readonly term = input.required<string>();
  readonly mono = input(false, { transform: booleanAttribute });
  readonly branch = input(false, { transform: booleanAttribute });
}
