import { ChangeDetectionStrategy, Component } from '@angular/core';

/**
 * Marks copy that is not final yet, such as the install command, version,
 * platforms and network values (MP Tutti Site, Landing: PlaceholderTag).
 */
@Component({
  selector: 'tutti-placeholder-tag',
  templateUrl: './placeholder-tag.html',
  styleUrl: './placeholder-tag.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'placeholder-tag' },
})
export class PlaceholderTag {}
