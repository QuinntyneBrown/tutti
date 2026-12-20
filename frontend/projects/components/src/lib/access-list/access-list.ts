import { ChangeDetectionStrategy, Component } from '@angular/core';

/**
 * Who may reach Tutti (Magic Patterns Settings Network Who can connect, L2-076): a bordered list of
 * `li[tutti-access-item]` rows. `<ul tutti-access-list>`
 */
@Component({
  selector: 'ul[tutti-access-list]',
  templateUrl: './access-list.html',
  styleUrl: './access-list.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'access-list' },
})
export class AccessList {}
