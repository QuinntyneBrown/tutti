import { ChangeDetectionStrategy, Component, computed, input, linkedSignal, output } from '@angular/core';
import { Button } from '../button/button';
import { Link } from '../link/link';
import { validateSafeUrl } from '../url-policy/url-policy';

export type LinkDisplayFormat = 'link' | 'button';

export interface LinkOptionsConfig {
  readonly label: string;
  readonly url: string;
  readonly displayFormat: LinkDisplayFormat;
  readonly openInNewTab: boolean;
}

@Component({
  selector: 'tutti-link-options-inspector-view',
  standalone: true,
  imports: [Link, Button],
  templateUrl: './link-options-inspector-view.html',
  styleUrl: './link-options-inspector-view.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LinkOptionsInspectorView {
  readonly config = input.required<LinkOptionsConfig>();
  readonly configChange = output<LinkOptionsConfig>();

  readonly draftUrl = linkedSignal(() => this.config().url);
  readonly urlValidation = computed(() => validateSafeUrl(this.draftUrl()));

  onLabelInput(label: string): void {
    this.configChange.emit({ ...this.config(), label });
  }

  onUrlInput(raw: string): void {
    this.draftUrl.set(raw);
    const res = validateSafeUrl(raw);
    if (res.ok && res.normalized) {
      this.configChange.emit({ ...this.config(), url: res.normalized });
    }
  }

  onFormatChange(displayFormat: LinkDisplayFormat): void {
    this.configChange.emit({ ...this.config(), displayFormat });
  }

  onOpenInNewTabChange(openInNewTab: boolean): void {
    this.configChange.emit({ ...this.config(), openInNewTab });
  }
}
