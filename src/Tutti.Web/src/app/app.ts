import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { NodeInfoStore } from './core/node-info';
import { RealtimeEvents } from './core/realtime-events';
import { Theme } from './core/theme';
import { FactoryLayout } from './shell/factory-layout/factory-layout';
import { JobList } from './jobs/job-list/job-list';
import { JobsStore } from './core/jobs-store';
import { SkipLink } from './shell/skip-link/skip-link';
import { TopBar } from './shell/top-bar/top-bar';

@Component({
  selector: 'app-root',
  imports: [SkipLink, TopBar, FactoryLayout, JobList],
  templateUrl: './app.html',
  styleUrl: './app.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class App {
  protected readonly node = inject(NodeInfoStore);

  constructor() {
    inject(Theme);
    inject(RealtimeEvents).start();
    this.node.load();
    inject(JobsStore).load();
  }
}
