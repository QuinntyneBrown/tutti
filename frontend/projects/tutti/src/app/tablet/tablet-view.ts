import { lifecycle } from '@tutti/components';
import type { IconName, TouchCardTone } from '@tutti/components';
import { computerName, sourceOf, timer, type Names } from '../core/job-view';
import type { JobStatus, JobSummary } from '../core/jobs-store';
import { relativeDay, type RunRow } from '../workflows/workflow-list';

/** The icon and colour of a status. The words beside it always say the same. */
export interface Look {
  readonly icon: IconName;
  readonly tone: TouchCardTone;
}

const JOB_LOOKS: Record<JobStatus, Look> = {
  Blocked: { icon: 'hourglass', tone: 'quiet' },
  Queued: { icon: 'clock', tone: 'quiet' },
  Running: { icon: 'loader', tone: 'running' },
  Succeeded: { icon: 'circle-check', tone: 'ok' },
  Failed: { icon: 'circle-x', tone: 'bad' },
  Cancelled: { icon: 'ban', tone: 'quiet' },
};

export function jobLook(status: JobStatus): Look {
  return JOB_LOOKS[status];
}

/** The look of a run or a step, whose status can be one that jobs don't have. */
export function runLook(status: string): Look {
  if (status === 'Paused' || status === 'Needs review') return { icon: 'pause', tone: 'warn' };
  if (status === 'Completed with gaps') return { icon: 'triangle-alert', tone: 'warn' };
  if (status === 'Continued') return JOB_LOOKS.Succeeded;
  return JOB_LOOKS[status as JobStatus] ?? JOB_LOOKS.Queued;
}

/** The line under a job's title: where it runs and for how long, why it waits, or when it ended. */
export function jobDetail(job: JobSummary, names: Names, now: number): string {
  const on = computerName(job.node, names);
  if (job.status === 'Running') {
    return [on, job.startedAt && timer(now - Date.parse(job.startedAt))].filter(Boolean).join(' · ');
  }
  if (job.status === 'Queued') return job.waiting?.message ?? 'Waiting for a computer';
  if (job.status === 'Blocked') {
    const count = job.dependsOn.length;
    return count ? `Waits for ${count} ${count === 1 ? 'job' : 'jobs'}` : 'Waits for another step';
  }
  return [lifecycle(job.status), job.completedAt && relativeDay(job.completedAt, new Date(now)), on].filter(Boolean).join(' · ');
}

/** The line under a run's name: why it needs the owner, or its status and when it started. */
export function runDetail(run: RunRow, now: number): string {
  return run.why || [lifecycle(run.status), relativeDay(run.createdAt, new Date(now))].join(' · ');
}

/** A repository that a new job can use, as a tile. */
export interface RepositoryTile {
  readonly key: string;
  readonly url: string;
  readonly ref: string | null;
  readonly label: string;
}

export function repositoryTile({ url, ref }: { url: string; ref?: string | null }): RepositoryTile {
  return { key: url + '#' + (ref ?? ''), url, ref: ref ?? null, label: sourceOf({ url }) };
}

/** The repositories of recent jobs, each once, with the branch where two would read the same. */
export function repositoryTiles(jobs: readonly JobSummary[], chosen: RepositoryTile | null, most = 6): RepositoryTile[] {
  const tiles = new Map<string, RepositoryTile>();
  if (chosen) tiles.set(chosen.url, chosen);
  for (const { repository } of jobs) {
    if (repository?.url && !tiles.has(repository.url)) tiles.set(repository.url, repositoryTile(repository));
  }
  return [...tiles.values()]
    .slice(0, most)
    .sort((a, b) => a.label.localeCompare(b.label))
    .map((tile, _, all) =>
      all.some((other) => other !== tile && other.label === tile.label)
        ? { ...tile, label: tile.url.replace(/\.git$/, '').split(/[/:]/).slice(-2).join('/') }
        : tile,
    );
}

/** Text for the ear: without the marks of Markdown, in sentences, because a browser cuts long speech off. */
export function sentences(text: string): string[] {
  const plain = text
    .replace(/```[\s\S]*?(```|$)/g, ' ')
    .replace(/\[([^\]]*)\]\([^)]*\)/g, '$1')
    .replace(/^\s*(?:#{1,6}|>|[-*+]|\d+\.)\s+/gm, '')
    .replace(/[*_`|]+/g, '');
  return plain
    .split(/\n+|(?<=[.!?])\s+/)
    .map((sentence) => sentence.trim())
    .filter((sentence) => /[\p{L}\p{N}]/u.test(sentence));
}
