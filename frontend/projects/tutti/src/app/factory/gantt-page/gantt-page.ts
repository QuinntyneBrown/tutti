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
import { Subscription } from 'rxjs';
import { Button, GanttView, PageLayout, type PlanActivity } from '@tutti/components';

interface Attempt {
  jobId: string;
  title: string;
  node: string;
  computer?: string;
  start: string;
  end?: string;
  status: string;
}

interface Usage {
  hours: number;
  busy: number;
  unavailable: number;
  percent?: number;
}

interface HistoryResponse {
  capacity?: Usage & { partial: boolean; computers: (Usage & { node: string; name: string })[] };
  now: string;
  incomplete: boolean;
  attempts: Attempt[];
}

const hour = 3_600_000;
function localInput(time: number): string {
  return new Date(time - new Date(time).getTimezoneOffset() * 60000).toISOString().slice(0, 16);
}

@Component({
  selector: 'app-gantt-page',
  imports: [Button, DatePipe, DecimalPipe, FormsModule, GanttView, PageLayout, RouterLink],
  templateUrl: './gantt-page.html',
  styleUrl: './gantt-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GanttPage {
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
        id: jobId + '/' + start,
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
    this.request = this.http.get<HistoryResponse>('/api/gantt', { params }).subscribe({
      next: (data) => {
        this.bounds.set({ start, end });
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
