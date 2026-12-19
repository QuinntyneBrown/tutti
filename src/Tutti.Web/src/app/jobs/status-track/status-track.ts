import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { JobStatus } from '../../core/jobs-store';
import { COLUMNS, columnOf } from '../columns';

/** Four segments, Blocked · Queued · Running · Done, after the Magic Patterns StatusTrack. */
@Component({
  selector: 'app-status-track',
  templateUrl: './status-track.html',
  styleUrl: './status-track.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StatusTrack {
  readonly status = input.required<JobStatus>();
  readonly hadDependencies = input(false);

  protected readonly segments = computed(() => {
    const status = this.status();
    const at = COLUMNS.indexOf(columnOf(status));
    return COLUMNS.map((column, i) => {
      if (column === 'blocked' && !this.hadDependencies() && status !== 'Blocked') return 'skipped';
      if (i < at) return 'passed';
      if (i > at) return 'empty';
      switch (status) {
        case 'Blocked':
          return 'blocked';
        case 'Queued':
          return 'waiting';
        case 'Running':
          return 'running';
        default:
          return status.toLowerCase();
      }
    });
  });
}
