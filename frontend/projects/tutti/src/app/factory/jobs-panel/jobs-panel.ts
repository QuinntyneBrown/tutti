import { SchedulesDialog } from '../../scheduling/schedules-dialog/schedules-dialog';
import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import {
  Button,
  EmptyState,
  Icon,
  JobList,
  Panel,
  Select,
  Skeleton,
  StatusTabs,
  TextField,
  type JobRow,
  type SelectOption,
  type StatusTab,
} from '@tutti/components';
import { ClientTokensStore } from '../../core/client-tokens';
import { Clock } from '../../core/clock';
import {
  FAILED_WINDOWS,
  JOB_KINDS,
  computerName,
  countsOf,
  jobRowOf,
  matches,
  namesOf,
  statusFilterOf,
  type BoardGroup,
  type StatusFilter,
} from '../../core/job-view';
import { PeersStore } from '../../core/peers-store';
import type { JobSummary } from '../../core/jobs-store';
import { JobsStore } from '../../core/jobs-store';
import { NewJobDialogState } from '../../core/new-job-dialog-state';
import { NodeInfoStore } from '../../core/node-info';

const STATUS_WORD: Record<StatusFilter, string> = {
  all: '',
  blocked: 'blocked',
  queued: 'queued',
  running: 'running',
  done: 'done',
  failed: 'failed',
};

const ORDER: readonly BoardGroup[] = ['blocked', 'queued', 'running', 'done'];
const STATUSES = new Set<string>(['all', ...ORDER, 'failed']);

/** Blocked, Queued, Running, Done; newest completed first in Done, newest created first otherwise (L2-036 AC10). */
function byBoard(a: JobSummary, b: JobSummary): number {
  const sa = statusFilterOf(a.status);
  const sb = statusFilterOf(b.status);
  const groupDiff = ORDER.indexOf(sa) - ORDER.indexOf(sb);
  if (groupDiff !== 0) return groupDiff;
  if (sa === 'done') {
    return (b.completedAt ?? b.createdAt).localeCompare(a.completedAt ?? a.createdAt);
  }
  return b.createdAt.localeCompare(a.createdAt);
}

/**
 * The Jobs panel (L2-036, L2-262, MP jobs list): status tabs with counts (including Failed),
 * search, kind filter, Computer filter (one, or a group: L2-264), on the Failed tab a Failed within
 * window (L2-264) and, once a listed job came from a client, the Sent by
 * filter (L2-063 AC4, AC5) over the library job list, kept in the URL
 * (`?status=&kind=&node=&within=&sender=&q=`) so a reload or a link keeps them; loading, empty,
 * no-results and error states. Every active job is loaded; done and failed jobs come 50 at a
 * time with Show more, and the Done and Failed tabs count their server totals (AC3, L2-262 AC1).
 * Long lists are virtualized by the library job list (L2-052). A row opens /jobs/:id (L2-038).
 */
@Component({
  selector: 'app-jobs-panel',
  imports: [SchedulesDialog, Panel, StatusTabs, TextField, Select, JobList, EmptyState, Skeleton, Button, Icon],
  templateUrl: './jobs-panel.html',
  styleUrl: './jobs-panel.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class JobsPanel {
  protected readonly jobs = inject(JobsStore);
  private readonly node = inject(NodeInfoStore);
  private readonly clock = inject(Clock);
  private readonly peers = inject(PeersStore);
  private readonly router = inject(Router);
  private readonly newJob = inject(NewJobDialogState);
  private readonly params = inject(ActivatedRoute).snapshot.queryParamMap;
  private readonly clientTokens = inject(ClientTokensStore);

  protected readonly status = signal<string>(asStatus(this.params.get('status')));
  protected readonly kind = signal(this.params.get('kind') ?? 'all');
  /** `all`, a computer's node id (L2-262 AC2), or `others` or `local-only` (L2-264 AC2). */
  protected readonly computer = signal(asFilter(this.params.get('node')));
  /** `any`, or how many minutes ago a job may have failed (L2-264 AC1). */
  protected readonly within = signal(asWindow(this.params.get('within')));
  protected readonly query = signal(this.params.get('q') ?? '');
  /** `all`, `app` or a client's id. */
  protected readonly sender = signal(this.params.get('sender') ?? 'all');

  protected readonly kinds: SelectOption[] = [
    { value: 'all', label: 'all kinds' },
    ...JOB_KINDS.map((k) => ({ value: k })),
  ];
  protected readonly windows: SelectOption[] = [
    { value: 'any', label: 'any time' },
    ...FAILED_WINDOWS.map((w) => ({ value: String(w.minutes), label: `last ${w.label}` })),
  ];
  /** The window in force: none off the Failed tab, where the filter is hidden. */
  private readonly windowInForce = computed(() =>
    this.status() === 'failed' ? (FAILED_WINDOWS.find((w) => String(w.minutes) === this.within()) ?? null) : null,
  );
  protected readonly loading = computed(() => this.jobs.state() === 'idle' || this.jobs.state() === 'loading');

  private readonly allLoadedJobs = computed(() => [
    ...this.jobs.items(),
    ...this.jobs.failedItems(),
    ...(this.jobs.nodeDone() ?? []),
    ...(this.jobs.nodeFailed() ?? []),
  ]);

  /** L2-063 AC5: the Sent by filter shows only once a listed job came from a client. */
  protected readonly showSender = computed(() => this.allLoadedJobs().some((j) => !!j.client));
  /** The filter in force: none while the Sent by filter is hidden. */
  private readonly senderInForce = computed(() => (this.showSender() ? this.sender() : 'all'));

  /**
   * Every computer the owner can filter by (L2-262 AC2): this computer first, then every known
   * peer and any computer referenced by loaded jobs, sorted by name.
   */
  private readonly computers = computed(() => {
    const self = this.node.node();
    const names = namesOf(self, this.peers.names());
    const others = new Map<string, string>();
    for (const p of this.peers.peers()) {
      if (p.nodeId !== self?.nodeId) {
        others.set(p.nodeId, p.name || computerName(p.nodeId, names) || p.nodeId);
      }
    }
    for (const j of this.allLoadedJobs()) {
      if (j.node && j.node !== self?.nodeId && !others.has(j.node)) {
        others.set(j.node, computerName(j.node, names) ?? j.node);
      }
    }
    const sorted = [...others]
      .map(([id, name]) => ({ id, name }))
      .sort((a, b) => a.name.localeCompare(b.name, undefined, { sensitivity: 'base' }));
    return self ? [{ id: self.nodeId, name: self.name }, ...sorted] : sorted;
  });

  protected readonly computerOptions = computed<SelectOption[]>(() => [
    { value: 'all', label: 'all computers' },
    ...this.computers()
      .filter((c) => c.id === this.node.node()?.nodeId)
      .map((c) => ({ value: c.id, label: 'this computer' })),
    { value: 'local-only', label: 'this computer only jobs' },
    { value: 'others', label: 'other computers' },
    ...this.computers()
      .filter((c) => c.id !== this.node.node()?.nodeId)
      .map((c) => ({ value: c.id, label: c.name })),
  ]);

  /**
   * Each client by id: the computer's own tokens (not revoked) by their name now, and every client a listed job came
   * from, peers' included, by the name it sent its newest job with. Sorted by name.
   */
  private readonly clients = computed(() => {
    const names = new Map<string, string>();
    const newest = [...this.allLoadedJobs()]
      .filter((j) => j.client)
      .sort((a, b) => a.createdAt.localeCompare(b.createdAt));
    for (const j of newest) names.set(j.client!.id, j.client!.name);
    for (const t of this.clientTokens.tokens()) {
      if (!t.revokedAt || names.has(t.id)) names.set(t.id, t.name);
    }
    return [...names]
      .map(([id, name]) => ({ id, name }))
      .sort((a, b) => a.name.localeCompare(b.name, undefined, { sensitivity: 'base' }));
  });
  protected readonly senderOptions = computed<SelectOption[]>(() => [
    { value: 'all', label: 'all senders' },
    { value: 'app', label: 'Tutti app' },
    ...this.clients().map((c) => ({ value: c.id, label: c.name })),
  ]);
  /** MP: "Nothing failed of kind test on Kofi's ThinkPad from Invoice bot matches “x”." Each filter in force adds its words. */
  protected readonly noResults = computed(() => {
    const status = STATUS_WORD[this.status() as StatusFilter] ?? '';
    const kind = this.kind() === 'all' ? '' : `of kind ${this.kind()}`;
    const nodeId = this.computer();
    const on =
      nodeId === 'all'
        ? ''
        : nodeId === 'others'
          ? 'on other computers'
          : nodeId === 'local-only'
            ? 'marked This computer only'
            : `on ${this.computers().find((c) => c.id === nodeId)?.name ?? 'that computer'}`;
    const sender = this.senderInForce();
    const from =
      sender === 'all'
        ? ''
        : sender === 'app'
          ? 'queued in the Tutti app'
          : `from ${this.clients().find((c) => c.id === sender)?.name ?? 'that client'}`;
    const query = this.query().trim();
    const window = this.windowInForce();
    const recent = window ? `in the last ${window.label}` : '';
    return ['Nothing', status, kind, on, from, recent, query ? `matches “${query}”` : recent ? '' : 'right now'].filter(Boolean).join(' ') + '.';
  });

  protected readonly tabs = computed<StatusTab[]>(() => {
    const counts = this.loading() ? null : countsOf(this.jobs.items());
    if (counts) {
      counts.done = Math.max(counts.done, this.jobs.doneTotal());
      counts.failed = Math.max(counts.failed, this.jobs.failedItems().length, this.jobs.failedTotal());
    }
    const tab = (id: StatusFilter, label: string): StatusTab => ({
      id,
      label,
      count: id === 'all' ? null : (counts?.[id] ?? null),
      controls: 'jobs-list',
    });
    return [
      tab('all', 'All'),
      tab('blocked', 'Blocked'),
      tab('queued', 'Queued'),
      tab('running', 'Running'),
      tab('done', 'Done'),
      tab('failed', 'Failed'),
    ];
  });

  private readonly source = computed<readonly JobSummary[]>(() => {
    const node = this.computer();
    if (this.status() === 'failed') return this.jobs.nodeFailed() ?? this.jobs.failedItems();
    const scoped = node !== 'all' ? this.jobs.nodeDone() : null;
    return scoped ? [...this.jobs.activeItems(), ...scoped] : this.jobs.items();
  });

  protected readonly rows = computed<JobRow[]>(() => {
    const items = this.source();
    const node = this.node.node();
    const names = namesOf(node, this.peers.names());
    const titles = new Map(this.allLoadedJobs().map((j) => [j.jobId, j.title]));
    const now = this.clock.now();
    const window = this.windowInForce();
    const filter = {
      status: this.status() as StatusFilter,
      kind: this.kind(),
      node: this.computer(),
      self: node?.nodeId,
      since: window ? now - window.minutes * 60_000 : null,
      query: this.query(),
      sender: this.senderInForce(),
    };
    return items
      .filter((j) => matches(j, filter))
      .sort(byBoard)
      .map((j) => jobRowOf(j, { names, now, titles }));
  });

  protected readonly count = computed(() => {
    const n = this.rows().length;
    return `${n} ${n === 1 ? 'job' : 'jobs'}`;
  });

  protected readonly showMore = computed(() => {
    const status = this.status();
    const node = this.computer();
    if (status === 'failed') {
      return this.jobs.nodeFailed() !== null
        ? this.jobs.hasMoreNodeFailed()
        : this.jobs.hasMoreFailed();
    }
    if (status === 'all' || status === 'done') {
      return node !== 'all' && this.jobs.nodeDone() !== null
        ? this.jobs.hasMoreNodeDone()
        : this.jobs.hasMoreDone();
    }
    return false;
  });

  protected readonly moreLabel = computed(() => {
    const status = this.status();
    const node = this.computer();
    if (status === 'failed') {
      const scoped = this.jobs.nodeFailed();
      const shown = scoped ? scoped.length : this.jobs.failedItems().length;
      const total = scoped ? this.jobs.nodeFailedTotal() : this.jobs.failedTotal();
      return `${shown} of ${total} failed jobs shown`;
    }
    const scoped = node !== 'all' ? this.jobs.nodeDone() : null;
    const shown = scoped ? scoped.length : this.doneLoaded();
    const total = scoped ? this.jobs.nodeDoneTotal() : this.jobs.doneTotal();
    return `${shown} of ${total} done jobs shown`;
  });

  protected readonly doneLoaded = computed(() => this.jobs.items().filter((j) => statusFilterOf(j.status) === 'done').length);

  constructor() {
    // The computer's own clients, for the Sent by filter's names (L2-063 AC4).
    this.clientTokens.load(true);
    // Keep the scoped server history in sync when older pages exist (L2-262 AC2, L2-264 AC3).
    effect(() => {
      const node = this.computer();
      const within = this.windowInForce()?.minutes ?? null;
      // Untracked: a reload refreshes the scope itself, so tracking its state would ask twice.
      untracked(() => this.jobs.selectNode(node === 'all' ? null : node, within));
    });
    // Filters live in the URL so a reload or a shared link keeps them.
    effect(() => {
      const wanted: Record<string, string | null> = {
        status: this.status() === 'all' ? null : this.status(),
        kind: this.kind() === 'all' ? null : this.kind(),
        node: this.computer() === 'all' ? null : this.computer(),
        within: this.windowInForce() ? this.within() : null,
        sender: this.sender() === 'all' ? null : this.sender(),
        q: this.query().trim() || null,
      };
      const current = this.router.parseUrl(this.router.url).queryParamMap;
      if (Object.entries(wanted).every(([key, value]) => current.get(key) === value)) return;
      void this.router.navigate([], { queryParams: wanted, queryParamsHandling: 'merge', replaceUrl: true });
    });
  }

  protected open(row: JobRow): void {
    void this.router.navigate(['/jobs', row.id], { queryParamsHandling: 'preserve' });
  }

  protected loadMore(): void {
    const status = this.status();
    const node = this.computer();
    if (status === 'failed') {
      if (this.jobs.nodeFailed() !== null) this.jobs.loadMoreNodeFailed();
      else this.jobs.loadMoreFailed();
      return;
    }
    if (node !== 'all' && this.jobs.nodeDone() !== null) this.jobs.loadMoreNodeDone();
    else this.jobs.loadMoreDone();
  }

  protected clearFilters(): void {
    this.status.set('all');
    this.kind.set('all');
    this.computer.set('all');
    this.within.set('any');
    this.sender.set('all');
    this.query.set('');
  }

  protected openNewJob(): void {
    this.newJob.open();
  }
}

function asStatus(value: string | null): StatusFilter {
  return value && STATUSES.has(value) ? (value as StatusFilter) : 'all';
}

function asWindow(value: string | null): string {
  return FAILED_WINDOWS.some((w) => String(w.minutes) === value) ? value! : 'any';
}

function asFilter(value: string | null): string {
  const trimmed = value?.trim();
  return trimmed && trimmed !== 'all' ? trimmed : 'all';
}
