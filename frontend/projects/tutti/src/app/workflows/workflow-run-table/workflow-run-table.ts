import { ChangeDetectionStrategy, Component, input, model } from '@angular/core';
import { RouterLink } from '@angular/router';
import { RunStatus, SortHeader, Table, type Sort } from '@tutti/components';
import { fullDate, progress, relativeDay, span, type RunRow } from '../workflow-list';

/** The Runs tab: one row per run (L2-293). */
@Component({
  selector: 'app-workflow-run-table',
  imports: [RouterLink, RunStatus, SortHeader, Table],
  templateUrl: './workflow-run-table.html',
  styleUrl: './workflow-run-table.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowRunTable {
  readonly rows = input.required<readonly RunRow[]>();
  readonly sort = model.required<Sort>();
  protected readonly day = relativeDay;
  protected readonly full = fullDate;
  protected readonly progress = progress;
  protected readonly span = span;
}
