import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { FullScreenService, Icon, type IconName } from '@tutti/components';
import { Clock } from '../../core/clock';
import { FactoryStore } from '../../core/factory-store';
import { clockTime, timer } from '../../core/job-view';
import { TabletActions } from '../tablet-actions/tablet-actions';
import { TabletWork } from '../tablet-work';

interface Line {
  readonly tone: 'warn' | 'bad' | 'running' | 'quiet';
  readonly icon: IconName;
  readonly text: string;
}

/** Three numbers and one line to read from about three metres. Taps outside the controls open Now. */
@Component({
  selector: 'app-tablet-glance',
  imports: [Icon, RouterLink, TabletActions],
  templateUrl: './tablet-glance.html',
  styleUrl: './tablet-glance.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:keydown.escape)': 'close()' },
})
export class TabletGlance {
  private readonly router = inject(Router);
  private readonly screen = inject(FullScreenService);
  private readonly work = inject(TabletWork);
  private readonly now = inject(Clock).now;
  protected readonly factory = inject(FactoryStore).factory;
  protected readonly time = computed(() => clockTime(this.now()));

  private readonly offline = computed(() => this.work.jobsState() === 'error' || this.work.workflowsState() === 'error');
  private readonly known = computed(() => this.work.jobsState() === 'ready' && this.work.workflowsState() === 'ready');
  /** Never old numbers: a dash until both lists are read, and when they can't be. */
  protected readonly numbers = computed(() => {
    const known = this.known();
    const number = (label: string, value: number, tone = '') => ({
      label, value: known ? String(value) : '–', tone: known && value ? tone : '',
    });
    return [
      number('Running', this.work.running().length),
      number('Need you', this.work.needsYou().length, 'warn'),
      number('Failed', this.work.failedToday(), 'bad'),
    ];
  });
  protected readonly line = computed<Line>(() => {
    if (this.offline()) return { tone: 'warn', icon: 'wifi-off', text: 'Can’t reach Tutti on this computer' };
    if (!this.known()) return { tone: 'quiet', icon: 'loader', text: 'Loading…' };
    const [run] = this.work.needsYou();
    if (run) {
      return run.status === 'Failed'
        ? { tone: 'bad', icon: 'circle-x', text: `${run.name} failed` }
        : { tone: 'warn', icon: 'pause', text: `${run.name} needs you` };
    }
    const longest = this.work.running().at(-1);
    if (!longest) return { tone: 'quiet', icon: 'circle-check', text: 'Nothing needs you' };
    const time = longest.startedAt ? ` · ${timer(this.now() - Date.parse(longest.startedAt))}` : '';
    return { tone: 'running', icon: 'loader', text: longest.title + time };
  });

  protected close(): void {
    if (!this.screen.active()) void this.router.navigateByUrl('/tablet');
  }
}
