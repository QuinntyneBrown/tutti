import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { NodeInfoStore } from './core/node-info';
import { RealtimeEvents } from './core/realtime-events';
import { Theme } from './core/theme';
import { FactoryLayout } from './shell/factory-layout/factory-layout';
import { JobList } from './jobs/job-list/job-list';
import { JobsStore } from './core/jobs-store';
import { SkipLink } from './shell/skip-link/skip-link';
import { TopBar } from './shell/top-bar/top-bar';
import { ToastRegion } from './shell/toast-region/toast-region';
import { NewJobDialog } from './jobs/new-job-dialog/new-job-dialog';
import { JobDetail } from './jobs/job-detail/job-detail';
import { JobRoute } from './core/job-route';

@Component({
  selector: 'app-root',
  imports: [SkipLink, TopBar, FactoryLayout, JobList, ToastRegion, NewJobDialog, JobDetail],
  host: { '(document:click)': 'followJobLink($event)' },
  templateUrl: './app.html',
  styleUrl: './app.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class App {
  protected readonly node = inject(NodeInfoStore);
  protected readonly newJobOpen = signal(false);
  protected readonly jobRoute = inject(JobRoute);
  private opener: HTMLElement | null = null;

  constructor() {
    inject(Theme);
    inject(RealtimeEvents).start();
    this.node.load();
    inject(JobsStore).load();
  }

  protected openNewJob(): void {
    this.opener = document.activeElement instanceof HTMLElement ? document.activeElement : null;
    this.newJobOpen.set(true);
  }

  protected closeNewJob(): void {
    this.newJobOpen.set(false);
    this.opener?.focus();
    this.opener = null;
  }

  protected openJob(id: string): void {
    this.opener = document.activeElement instanceof HTMLElement ? document.activeElement : null;
    this.jobRoute.open(id);
  }

  protected closeJob(): void {
    this.jobRoute.close();
    this.opener?.focus();
    this.opener = null;
  }

  /** In-app links to `?job=<id>` (toasts, dependencies) open the drawer without a reload. */
  protected followJobLink(event: MouseEvent): void {
    if (event.defaultPrevented || event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
    const link = (event.target as Element | null)?.closest?.('a[href^="?job="]');
    if (!link) return;
    const id = new URLSearchParams(link.getAttribute('href')!.slice(1)).get('job');
    if (!id) return;
    event.preventDefault();
    if (!this.opener) this.opener = document.activeElement instanceof HTMLElement ? document.activeElement : null;
    this.jobRoute.open(id);
  }
}
