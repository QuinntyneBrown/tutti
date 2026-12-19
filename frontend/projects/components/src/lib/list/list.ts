import { ChangeDetectionStrategy, Component, ViewEncapsulation } from '@angular/core';

/**
 * A short collection where each row is one thing (design system "List"), on a native `<ul>`:
 * `<ul tutti-list><li tutti-list-item label="…" meta="…">…</li></ul>`. An interactive row is a
 * single `<a tutti-list-item interactive>` or `<button tutti-list-item interactive>` inside a plain `<li>`.
 *
 * The row styles live here, not encapsulated and scoped to the `list` block, so they apply to
 * rows whatever element carries them.
 */
@Component({
  selector: 'ul[tutti-list], ol[tutti-list]',
  templateUrl: './list.html',
  styleUrl: './list.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  encapsulation: ViewEncapsulation.None,
  host: { class: 'list' },
})
export class List {}
