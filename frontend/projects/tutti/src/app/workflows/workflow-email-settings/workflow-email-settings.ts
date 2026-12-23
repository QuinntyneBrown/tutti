import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, ElementRef, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Button, FormField, Icon, TextField } from '@tutti/components';

const url = '/api/workflows/email';
interface Account {
  email: string;
  host: string;
  port: number;
  username: string;
}
type Settings = { configured: false } | ({ configured: true } & Account);

/** Local to this computer. The workflow editor only receives the opt-in choice. */
@Component({
  selector: 'app-workflow-email-settings',
  imports: [Button, FormField, Icon, TextField],
  templateUrl: './workflow-email-settings.html',
  styleUrl: './workflow-email-settings.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowEmailSettings {
  private readonly http = inject(HttpClient);
  private readonly hostElement = inject<ElementRef<HTMLElement>>(ElementRef);
  protected readonly account = signal<Account | undefined>(undefined);
  protected readonly view = signal<'loading' | 'unavailable' | 'saved' | 'edit' | 'remove'>(
    'loading',
  );
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly email = signal('');
  protected readonly host = signal('');
  protected readonly port = signal('587');
  protected readonly username = signal('');
  protected readonly password = signal('');

  constructor() {
    void this.load();
  }

  reveal(): void {
    const details = this.hostElement.nativeElement.querySelector('details');
    if (details) {
      details.open = true;
      details.querySelector('summary')?.focus();
    }
  }

  protected async load(): Promise<void> {
    this.view.set('loading');
    this.error.set('');
    try {
      const data = await firstValueFrom(this.http.get<Settings>(url));
      this.account.set(data.configured ? data : undefined);
      this.reset();
    } catch {
      this.view.set('unavailable');
    }
  }

  protected reset(edit = false): void {
    const account = this.account();
    this.email.set(account?.email ?? '');
    this.host.set(account?.host ?? '');
    this.port.set(String(account?.port ?? 587));
    this.username.set(account?.username ?? '');
    this.password.set('');
    this.error.set('');
    this.view.set(account && !edit ? 'saved' : 'edit');
  }

  protected async save(remove = false): Promise<void> {
    if (this.busy()) return;
    const account: Account = {
      email: this.email().trim(),
      host: this.host().trim(),
      port: Number(this.port()),
      username: this.username().trim(),
    };
    if (!remove && (!/^\d+$/.test(this.port()) || account.port < 1 || account.port > 65535)) {
      this.error.set('Enter a port from 1 to 65535.');
      return;
    }
    this.busy.set(true);
    this.error.set('');
    try {
      await firstValueFrom(
        remove
          ? this.http.delete(url)
          : this.http.put(url, { ...account, password: this.password() }),
      );
      this.account.set(remove ? undefined : account);
      this.reset();
    } catch (e) {
      this.error.set(
        (e instanceof HttpErrorResponse && e.error?.title) ||
          'Couldn’t update email settings. Try again.',
      );
    } finally {
      this.busy.set(false);
    }
  }
}
