import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/** The job's kind as a quiet mono tag (Magic Patterns KindTag): `<tutti-kind-tag kind="implement" />`. */
@Component({
  selector: 'tutti-kind-tag',
  templateUrl: './kind-tag.html',
  styleUrl: './kind-tag.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'kind-tag' },
})
export class KindTag {
  /** Exactly the kind value: spec, design, implement, test, review, custom. */
  readonly kind = input.required<string>();
}
