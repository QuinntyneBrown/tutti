import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  inject,
  signal,
  computed,
} from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Button, PageLayout } from '@tutti/components';
import { firstValueFrom } from 'rxjs';
import { FactoryStore } from '../core/factory-store';

interface Computer {
  id: string;
  name: string;
  reason: string;
  status: string;
  accepting: boolean;
  free: number;
  local: boolean;
  seen: string;
  version?: string;
  supportsCheck: boolean;
  endpoint?: string;
  path?: { reason: string; group?: string; direct?: string; receipt?: string };
  capabilities: string[];
  missing: string[];
}
interface Snapshot {
  at: string;
  version: string;
  member: boolean;
  lastSuccess?: string;
  affectedJob?: { jobId: string; title: string; dependsOn: string[] };
  mode: string;
  interfaces: string[];
  discovery: string;
  computers: Computer[];
  profiles: {
    name: string;
    source: string;
    readiness: string;
    checkedAt?: string;
    installed: boolean;
    version?: string;
    reason?: string;
  }[];
  attempts: number;
  nextAttempt?: string;
  sync: {
    peer: string;
    origin: string;
    contiguous: number;
    to: number;
    retries: number;
    progress: string;
  }[];
  history: { events: { secondsAgo: number; code: string; count: number }[] };
}
interface Check {
  node: string;
  jobId: string;
  agent: string;
  name: string;
  status: string;
  reason?: string;
  duration?: number;
}
interface Evidence {
  status: string;
  node?: string;
  startedAt?: string;
  completedAt?: string;
  reason?: string;
  result?: { summary: string };
}

@Component({
  selector: 'app-diagnostics-page',
  imports: [PageLayout, Button, RouterLink, DatePipe],
  templateUrl: './diagnostics-page.html',
  styleUrl: './diagnostics-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DiagnosticsPage {
  private http = inject(HttpClient);
  private destroy = inject(DestroyRef);
  protected factory = inject(FactoryStore);
  private job = inject(ActivatedRoute).snapshot.queryParamMap.get('jobId');
  protected report = signal<Snapshot | null>(null);
  protected busy = signal(false);
  protected problem = signal('');
  protected message = signal('');
  protected selected = signal<string[]>([]);
  protected checks = signal<Check[]>([]);
  protected active = computed(() =>
    this.checks().filter((c) =>
      ['Queued', 'Running', 'Claimed', 'Started', 'Blocked'].includes(c.status),
    ),
  );
  protected unresolved = computed(() =>
    this.checks().filter(
      (c, index, all) =>
        ['Failed', 'Cancelled', 'Unverified'].includes(c.status) &&
        !all.slice(index + 1).some((other) => other.node === c.node),
    ),
  );
  protected stale = signal(false);
  protected unavailable = computed(() => this.selected().filter((id) => !this.available(id)));
  private available(id: string) {
    return (
      this.report()?.member &&
      this.report()?.computers.some((c) => c.id === id && c.supportsCheck && c.status === 'online')
    );
  }
  protected removeUnavailable() {
    this.selected.set(this.selected().filter((id) => this.available(id)));
  }
  private reading = false;
  private revision = 0;
  private poll?: ReturnType<typeof setTimeout>;
  constructor() {
    const timer = setInterval(() => {
      if (!document.hidden && !this.reading && !this.busy()) void this.load('', true);
    }, 5000);
    this.destroy.onDestroy(() => {
      clearInterval(timer);
      clearTimeout(this.poll);
    });
    void this.load();
  }
  protected async load(action = '', automatic = false) {
    if (this.busy()) return;
    const revision = ++this.revision;
    this.reading = true;
    if (!automatic) {
      this.busy.set(true);
      this.problem.set('');
      this.message.set('');
    }
    try {
      if (action) {
        await firstValueFrom(this.http.post('/api/diagnostics/' + action, {}));
        await new Promise((resolve) => setTimeout(resolve, action === 'repair' ? 3200 : 1000));
      }
      const report = await firstValueFrom(
        this.http.get<Snapshot>('/api/diagnostics', {
          params: this.job ? { jobId: this.job } : {},
        }),
      );
      if (revision !== this.revision) return;
      this.report.set(report);
      this.stale.set(false);
      if (action)
        this.message.set(
          'Fresh check complete. ' +
            report.computers.filter((c) => c.reason === 'ready').length +
            ' computers ready.',
        );
    } catch (e) {
      if (revision !== this.revision) return;
      if (e instanceof HttpErrorResponse && e.status === 429)
        this.problem.set('Wait ten seconds before checking again.');
      else this.stale.set(true);
    } finally {
      if (revision === this.revision) this.reading = false;
      if (!automatic) this.busy.set(false);
    }
  }
  protected advice(c: Computer) {
    const advice = this.actionFor(c);
    const path =
      c.path?.reason === 'direct-only'
        ? 'Direct replies work. Multicast is unconfirmed. Tutti will keep checking automatically.'
        : '';
    return [advice, path].filter(Boolean).join(' ');
  }
  private actionFor(c: Computer) {
    if (c.status !== 'online')
      return 'Check Wi-Fi and the selected interface. Update both nodes to 0.1.100 or later. Check Windows Tutti mesh UDP 47700 and 47701 or macOS incoming access for Tutti.Node.';
    if (c.accepting === false || c.reason === 'paused')
      return (
        'To resume work, enable Accept jobs in Tutti Settings on ' +
        c.name +
        '. Queued jobs will wait until then.'
      );
    if (!c.supportsCheck)
      return 'Update Tutti to 0.1.101 or later on this computer and recheck before verification.';
    if (c.reason === 'dependencies') return 'Wait for predecessor jobs to finish.';
    if (!c.capabilities.includes('agent:codex'))
      return 'Check codex login status as the Tutti user. On Windows set TUTTI_AGENT_CODEX_BIN to the native codex.exe and restart Tutti when idle.';
    if (c.reason === 'busy') return 'Wait for a free slot.';
    if (c.reason === 'clock-skew') return 'Check automatic time settings on both computers.';
    if (c.reason === 'kind') return 'Review accepted job kinds in local Settings.';
    if (c.reason === 'unreachable') return 'Check UDP replies and local firewall permissions.';
    return c.missing.length ? 'Missing ' + c.missing.join(', ') : '';
  }
  protected async copy(c: Computer) {
    try {
      await navigator.clipboard.writeText(c.name + ' — ' + this.advice(c));
      this.message.set('Instructions copied.');
    } catch {
      this.problem.set('Copy the instructions from the computer row.');
    }
  }
  protected select(id: string) {
    this.selected.update((ids) => (ids.includes(id) ? ids.filter((x) => x !== id) : [...ids, id]));
  }
  protected async start(retry = false) {
    if (this.busy() || this.active().length) return;
    const nodes = retry ? [...new Set(this.unresolved().map((c) => c.node))] : this.selected();
    if (!nodes.length || this.stale()) return;
    if (nodes.some((id) => !this.available(id))) {
      this.problem.set('Wait for the selected computers to reconnect before starting checks.');
      return;
    }
    this.busy.set(true);
    this.problem.set('');
    try {
      const rows = await firstValueFrom(
        this.http.post<Check[]>('/api/diagnostics/verify', { nodes, agent: 'codex' }),
      );
      this.checks.update((old) => [
        ...old,
        ...rows.map((r) => ({
          ...r,
          name: this.report()?.computers.find((c) => c.id === r.node)?.name ?? r.node,
          status: 'Queued',
        })),
      ]);
      void this.refresh();
    } catch {
      this.problem.set('Could not start checks. Refresh the computer list.');
    } finally {
      this.busy.set(false);
    }
  }
  private async refresh() {
    clearTimeout(this.poll);
    try {
      await Promise.all(
        this.active().map(async (c) => {
          const j = await firstValueFrom(this.http.get<Evidence>('/api/jobs/' + c.jobId));
          const valid =
            j.node === c.node &&
            j.result?.summary === 'fixture-v1 · 3/3 passed · codex · ' + c.node.replaceAll('-', '');
          const status =
            j.status === 'Succeeded'
              ? valid
                ? 'Passed'
                : 'Unverified'
              : j.status === 'Running'
                ? j.startedAt
                  ? 'Started'
                  : 'Claimed'
                : j.status;
          const duration =
            j.startedAt && j.completedAt
              ? Math.max(
                  0,
                  Math.round((Date.parse(j.completedAt) - Date.parse(j.startedAt)) / 1000),
                )
              : undefined;
          this.checks.update((list) =>
            list.map((x) =>
              x.jobId === c.jobId
                ? {
                    ...x,
                    status,
                    duration,
                    reason:
                      status === 'Unverified'
                        ? 'Executor or test evidence did not match.'
                        : (j.result?.summary ?? j.reason),
                  }
                : x,
            ),
          );
        }),
      );
    } catch {
      this.problem.set('Waiting for job updates. Retrying…');
    }
    if (this.active().length && !this.destroy.destroyed)
      this.poll = setTimeout(() => void this.refresh(), 2000);
  }
  protected async cancel() {
    try {
      await Promise.all(
        this.active().map((c) =>
          firstValueFrom(this.http.post('/api/jobs/' + c.jobId + '/cancel', {})),
        ),
      );
    } catch {
      this.problem.set('Could not cancel every check. Open the job for details.');
    }
  }
}
