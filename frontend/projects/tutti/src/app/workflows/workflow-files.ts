import { HttpClient, HttpErrorResponse, type HttpResponse } from '@angular/common/http';
import { afterNextRender, DestroyRef, inject, Injectable, Injector, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { templatesUrl, type WorkflowDefinition } from './workflow';

const base = '/api/workflows';
const attachment = { observe: 'response', responseType: 'blob' } as const;
const chooseFile = 'Choose a Tutti workflow JSON file up to 1 MiB.';

/** Transient navigation info. Never put prompts in a URL or history.state. */
export class UploadedWorkflow {
  constructor(readonly definition: WorkflowDefinition) {}
}

/** One transfer at a time within a workflow page. Navigation cancels the request. */
@Injectable()
export class WorkflowFiles {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);
  private readonly destroy = inject(DestroyRef);
  readonly active = signal('');
  readonly error = signal('');

  upload(input: HTMLInputElement): void {
    const file = input.files?.[0];
    input.value = ''; // Allow the same file after an error.
    if (!file || this.active()) return;
    if (!/\.json$/i.test(file.name) || !file.size || file.size > 1024 * 1024) {
      this.error.set(chooseFile);
      return;
    }
    void this.transfer('upload', async () => {
      // Send the original bytes. Parsing in the browser would discard duplicate keys.
      const definition = await firstValueFrom(
        this.http
          .post<WorkflowDefinition>(base + '/upload', file, {
            headers: { 'Content-Type': 'application/json' },
          })
          .pipe(takeUntilDestroyed(this.destroy)),
      );
      await this.router.navigate(['/workflows/new'], { info: new UploadedWorkflow(definition) });
    });
  }

  download(id: string, template = false): void {
    const url = (template ? templatesUrl : base) + '/' + encodeURIComponent(id) + '/download';
    void this.transfer(template ? id : 'download', async () => {
      const response = await firstValueFrom(
        this.http.get(url, attachment).pipe(takeUntilDestroyed(this.destroy)),
      );
      this.save(response);
    });
  }

  downloadDraft(build: () => Promise<WorkflowDefinition>): void {
    void this.transfer('download', async () => {
      const draft = await build();
      if (this.destroy.destroyed) return;
      const response = await firstValueFrom(
        this.http
          .post(base + '/download', draft, attachment)
          .pipe(takeUntilDestroyed(this.destroy)),
      );
      this.save(response);
    });
  }

  private save(response: HttpResponse<Blob>): void {
    // The node emits an ASCII slug. Never turn an HTML error page into a download.
    const header = response.headers.get('content-disposition') ?? '';
    const name = /(?:^|;\s*)filename="?([a-z0-9-]+\.workflow\.json)"?(?:;|$)/i.exec(header)?.[1];
    const blob = response.body;
    if (!name || !blob?.size || blob.type.split(';')[0] !== 'application/json')
      throw new Error('Invalid workflow attachment');
    const link = document.createElement('a');
    link.href = URL.createObjectURL(blob);
    link.download = name;
    link.click();
    setTimeout(() => URL.revokeObjectURL(link.href), 1000);
  }

  private async transfer(key: string, work: () => Promise<void>): Promise<void> {
    if (this.active()) return;
    const button = document.activeElement;
    this.error.set('');
    this.active.set(key);
    try {
      await work();
    } catch (error) {
      this.error.set(await this.message(error, key === 'upload'));
    } finally {
      this.active.set('');
      if (button instanceof HTMLButtonElement && !this.destroy.destroyed)
        afterNextRender(
          () => {
            if (button.isConnected && document.activeElement === document.body)
              button.focus({ preventScroll: true });
          },
          { injector: this.injector },
        );
    }
  }

  private async message(error: unknown, upload: boolean): Promise<string> {
    if (error instanceof HttpErrorResponse) {
      if (error.status === 413) return 'Keep the workflow file within 1 MiB.';
      if (error.status === 400) {
        let problem = error.error;
        // HttpClient also wraps validation errors in a Blob for attachment requests.
        if (problem instanceof Blob)
          problem = await problem
            .text()
            .then(JSON.parse)
            .catch(() => null);
        if (typeof problem?.title === 'string') return problem.title;
      }
    }
    return upload
      ? 'Couldn’t upload the workflow. Try again.'
      : 'Couldn’t download the workflow. Try again.';
  }
}
