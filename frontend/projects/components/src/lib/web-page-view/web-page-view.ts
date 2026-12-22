import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { DomSanitizer, SafeResourceUrl } from '@angular/platform-browser';
import { validateSafeUrl } from '../url-policy/url-policy';

@Component({
  selector: 'tutti-web-page-view',
  standalone: true,
  templateUrl: './web-page-view.html',
  styleUrl: './web-page-view.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WebPageView {
  private readonly sanitizer = inject(DomSanitizer);

  readonly title = input<string>('Embedded page');
  readonly url = input<string>('');
  readonly allowScripts = input<boolean>(false);
  readonly loadFailed = input<boolean>(false);

  readonly retry = output<void>();

  readonly validation = computed(() => validateSafeUrl(this.url()));

  readonly safeUrl = computed<SafeResourceUrl | null>(() => {
    const res = this.validation();
    if (!res.ok || !res.normalized) return null;
    return this.sanitizer.bypassSecurityTrustResourceUrl(res.normalized);
  });

  onRetry(): void {
    this.retry.emit();
  }
}
