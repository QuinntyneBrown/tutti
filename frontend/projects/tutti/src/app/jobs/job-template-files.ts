import { HttpClient, HttpErrorResponse, type HttpResponse } from '@angular/common/http';
import { afterNextRender, DestroyRef, inject, Injectable, Injector, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { firstValueFrom } from 'rxjs';
import { jobTemplatesUrl, type JobTemplateDefinition } from './job-template';

const attachment = { observe: 'response', responseType: 'blob' } as const;
const chooseFile = 'Choose a Tutti job JSON file up to 1 MiB.';

/** One .job.json transfer at a time, mirroring WorkflowFiles (L2-314, L2-316). */
@Injectable({ providedIn: 'root' })
export class JobTemplateFiles {
  private readonly http = inject(HttpClient);
  private readonly injector = inject(Injector);
  private readonly destroy = inject(DestroyRef);
  readonly active = signal('');
  readonly error = signal('');

  async upload(input: HTMLInputElement): Promise<JobTemplateDefinition | null> {
    const file = input.files?.[0];
    input.value = ''; // Allow selecting the same file after an error.
    if (!file || this.active()) return null;
    if (!/\.json$/i.test(file.name) || !file.size || file.size > 1024 * 1024) {
      this.error.set(chooseFile);
      return null;
    }
    let result: JobTemplateDefinition | null = null;
    await this.transfer('upload', async () => {
      result = await firstValueFrom(
        this.http
          .post<JobTemplateDefinition>(jobTemplatesUrl + '/upload', file, {
            headers: { 'Content-Type': 'application/json' },
          })
          .pipe(takeUntilDestroyed(this.destroy)),
      );
    });
    return result;
  }

  download(id: string): void {
    const url = jobTemplatesUrl + '/' + encodeURIComponent(id) + '/download';
    void this.transfer(id, async () => {
      const response = await firstValueFrom(
        this.http.get(url, attachment).pipe(takeUntilDestroyed(this.destroy)),
      );
      this.save(response);
    });
  }

  downloadDraft(draft: JobTemplateDefinition): void {
    void this.transfer('download', async () => {
      const response = await firstValueFrom(
        this.http
          .post(jobTemplatesUrl + '/download', draft, attachment)
          .pipe(takeUntilDestroyed(this.destroy)),
      );
      this.save(response);
    });
  }

  private save(response: HttpResponse<Blob>): void {
    const header = response.headers.get('content-disposition') ?? '';
    const name = /(?:^|;\s*)filename="?([a-z0-9-]+\.job\.json)"?(?:;|$)/i.exec(header)?.[1];
    const blob = response.body;
    if (!name || !blob?.size || blob.type.split(';')[0] !== 'application/json')
      throw new Error('Invalid job template attachment');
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
      if (error.status === 413) return 'Keep the job file within 1 MiB.';
      if (error.status === 400) {
        let problem = error.error;
        if (problem instanceof Blob)
          problem = await problem
            .text()
            .then(JSON.parse)
            .catch(() => null);
        if (typeof problem?.title === 'string') return problem.title;
      }
    }
    return upload
      ? 'Couldn’t upload the job template. Try again.'
      : 'Couldn’t download the job template. Try again.';
  }
}
