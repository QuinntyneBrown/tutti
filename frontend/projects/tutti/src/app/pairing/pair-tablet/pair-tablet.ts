import { HttpClient, HttpErrorResponse, provideHttpClient } from '@angular/common/http';
import { ApplicationConfig, ChangeDetectionStrategy, Component, DOCUMENT, inject, provideBrowserGlobalErrorListeners, signal } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { Button, FormField, InlineMessage, Lockup, TextField, ThemeService } from '@tutti/components';
import { deviceName } from '../device-name';

export const pairingConfig: ApplicationConfig = { providers: [provideBrowserGlobalErrorListeners(), provideHttpClient()] };

/**
 * All that a device on the home network gets until it is paired (L2-304, MP Tablet mode): it asks for the code that
 * the computer shows. The right one gives this browser a cookie, and tablet mode opens.
 */
@Component({
  selector: 'app-root',
  imports: [Button, FormField, InlineMessage, Lockup, TextField],
  templateUrl: './pair-tablet.html',
  styleUrl: './pair-tablet.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PairTablet {
  private readonly http = inject(HttpClient);
  private readonly document = inject(DOCUMENT);
  protected readonly code = signal('');
  protected readonly busy = signal(false);
  protected readonly problem = signal<'wrong' | 'unreachable' | null>(null);

  constructor() {
    inject(ThemeService); // Dark or light, as this device last chose.
    inject(Title).setTitle('Pair this tablet · Tutti');
    this.document.documentElement.dataset['density'] = 'tablet';
  }

  protected type(code: string): void {
    this.code.set(code);
    this.problem.set(null);
  }

  protected pair(event: Event): void {
    event.preventDefault();
    if (this.busy()) return;
    const code = this.code().replace(/\s/g, '');
    this.problem.set(/^\d{6}$/.test(code) ? null : 'wrong');
    if (this.problem()) return;
    this.busy.set(true);
    this.http.post('/api/pairing', { code, name: deviceName(this.document.defaultView!.navigator) }).subscribe({
      next: () => this.document.location.replace('/tablet'),
      error: (error: HttpErrorResponse) => {
        this.busy.set(false);
        this.problem.set(error.status === 403 ? 'wrong' : 'unreachable');
      },
    });
  }
}
