import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { NewJobDialogState } from '../../core/new-job-dialog-state';
import { Subscription } from 'rxjs';
import { Button, TimeAxis, GanttView, PageLayout, type PlanActivity } from '@tutti/components';

interface Attempt {
  jobId: string;
  title: string;
  node: string;
  computer?: string;
  start: string;
  end?: string;
  status: string;
  scheduled?: boolean;
  slot?: number;
  estimate?: { samples: number; confidence: string; source: string };
}

interface Usage {
  hours: number;
  busy: number;
  unavailable: number;
  percent?: number;
}

interface Summary extends Usage {
  slots: number;
  occupied: number;
  needed: number;
  firstGap?: string;
  queueEnd?: string;
}
interface HistoryResponse {
  summary?: Summary & {
    computers: (Summary & {
      node: string;
      gaps: { slot: number; start: string; end: string; reason: string }[];
    })[];
  };
  capacity?: Usage & { partial: boolean; computers: (Usage & { node: string; name: string })[] };
  now: string;
  incomplete: boolean;
  until?: string;
  computers?: { id: string; name: string; reason: string; slots: number; free: number }[];
  blocked?: { jobId: string; title: string; reason: string; scheduled?: boolean }[];
  deferred?: number;
  attempts: Attempt[];
}

const hour = 3_600_000;
function localInput(time: number): string {
  return new Date(time - new Date(time).getTimezoneOffset() * 60000).toISOString().slice(0, 16);
}

@Component({
  selector: 'app-gantt-page',
  imports: [
    Button,
    DatePipe,
    DecimalPipe,
    FormsModule,
    TimeAxis,
    GanttView,
    PageLayout,
    RouterLink,
  ],
  templateUrl: './gantt-page.html',
  styleUrl: './gantt-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GanttPage {
  readonly newJob = inject(NewJobDialogState);
  private readonly http = inject(HttpClient);
  private request?: Subscription;
  readonly presets = [
    { label: '6h', hours: 6 },
    { label: '24h', hours: 24 },
    { label: '3d', hours: 72 },
    { label: '7d', hours: 168 },
    { label: '30d', hours: 720 },
  ];
  readonly bounds = signal({ start: Date.now() - 24 * hour, end: Date.now() });
  readonly duration = computed(() => this.bounds().end - this.bounds().start);
  readonly live = signal(true);
  readonly data = signal<HistoryResponse | null>(null);
  readonly failed = signal(false);
  readonly selection = signal<string | null>(null);
  readonly forecast = signal(false);
  readonly lanes = computed(() => {
    const { start, end } = this.bounds();
    const groups = new Map(this.groups().map((g) => [g.id, g.rows]));
    return (this.data()?.computers ?? []).map((c) => ({
      ...c,
      summary: this.data()?.summary?.computers.find((pc) => pc.node === c.id),
      slotsList: Array.from(
        { length: ['busy', 'ready'].includes(c.reason) ? c.slots : 0 },
        (_, i) => ({
          slot: i + 1,
          bars: (groups.get(c.id) ?? [])
            .filter((r) => r.attempt.slot === i + 1)
            .map((r) => ({
              ...r,
              left: (100 * (r.start - start)) / (end - start),
              width: (100 * (Math.min(end, r.end) - r.start)) / (end - start),
            })),
        }),
      ),
    }));
  });
  mode(forecast: boolean) {
    this.forecast.set(forecast);
    this.selection.set(null);
    this.follow(Math.min(720, this.duration() / hour));
  }
  readonly groups = computed(() => {
    const data = this.data();
    if (!data) return [];
    const groups = new Map<
      string,
      { name: string; rows: (PlanActivity & { attempt: Attempt })[] }
    >();
    for (const attempt of data.attempts) {
      const { node, title, jobId, start, end, status } = attempt;
      const group = groups.get(node) ?? { name: attempt.computer || node, rows: [] };
      group.rows.push({
        id: this.forecast() ? jobId : jobId + '/' + start,
        group: node,
        name: title || jobId,
        attempt,
        start: Date.parse(start),
        end: Date.parse(end || data.now),
        notes: status,
        status: !end ? 'in-progress' : status === 'Succeeded' ? 'completed' : 'aborted',
      });
      groups.set(node, group);
    }
    return [...groups.entries()].map(([id, group]) => ({
      id,
      name: group.name,
      rows: group.rows.sort((a, b) => a.start - b.start),
    }));
  });
  readonly selected = computed(() =>
    this.groups()
      .flatMap((g) => g.rows)
      .find((r) => r.id === this.selection()),
  );
  from = '';
  to = '';
  validation = '';
  editing = false;

  constructor() {
    this.follow(24);
    const timer = setInterval(() => {
      if (this.live() && this.request?.closed && !document.hidden) this.load(true);
    }, 15000);
    inject(DestroyRef).onDestroy(() => {
      clearInterval(timer);
      this.request?.unsubscribe();
    });
  }

  follow(hours = this.duration() / hour) {
    this.show(Date.now(), hours * hour, true);
  }

  pan(direction: number) {
    this.show(
      Math.min(Date.now(), this.bounds().end + direction * this.duration()),
      this.duration(),
      false,
    );
  }

  zoom(factor: number) {
    this.show(this.bounds().end, Math.max(60000, this.duration() * factor), this.live());
  }

  apply() {
    const start = Date.parse(this.from);
    const end = Date.parse(this.to);
    if (!(end > start)) {
      this.validation = 'End must follow start.';
      return;
    }
    this.show(end, end - start, false);
  }

  private show(end: number, duration: number, live: boolean) {
    if (new Date(end - duration).getUTCFullYear() < 1 || new Date(end).getUTCFullYear() > 9999) {
      this.validation = 'Choose dates between years 1 and 9999.';
      return;
    }
    this.validation = '';
    this.editing = false;
    this.live.set(live);
    this.bounds.set({ start: end - duration, end });
    this.load();
  }

  load(refresh = false) {
    this.request?.unsubscribe();
    if (!refresh) {
      this.failed.set(false);
      this.data.set(null);
    }
    const end = this.live() ? Date.now() : this.bounds().end;
    const start = end - this.duration();
    const params = { from: new Date(start).toISOString(), to: new Date(end).toISOString() };
    const request = this.forecast()
      ? this.http.get<HistoryResponse>('/api/gantt/forecast', {
          params: { minutes: Math.max(1, Math.round(this.duration() / 60000)) },
        })
      : this.http.get<HistoryResponse>('/api/gantt', { params });
    this.request = request.subscribe({
      next: (data) => {
        this.bounds.set(
          data.until
            ? { start: Date.parse(data.now), end: Date.parse(data.until) }
            : { start, end },
        );
        if (!this.editing) {
          this.from = localInput(start);
          this.to = localInput(end);
        }
        this.data.set(data);
        this.failed.set(false);
      },
      error: () => this.failed.set(true),
    });
  }
}
