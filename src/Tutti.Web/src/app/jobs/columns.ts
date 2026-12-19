import { JobStatus } from '../core/jobs-store';

export type Column = 'blocked' | 'queued' | 'running' | 'done';
export const COLUMNS: readonly Column[] = ['blocked', 'queued', 'running', 'done'];
export const COLUMN_LABEL: Record<Column, string> = { blocked: 'Blocked', queued: 'Queued', running: 'Running', done: 'Done' };
export const KINDS = ['spec', 'design', 'implement', 'test', 'review', 'custom'] as const;

export function columnOf(status: JobStatus): Column {
  switch (status) {
    case 'Blocked':
      return 'blocked';
    case 'Queued':
      return 'queued';
    case 'Running':
      return 'running';
    default:
      return 'done';
  }
}
