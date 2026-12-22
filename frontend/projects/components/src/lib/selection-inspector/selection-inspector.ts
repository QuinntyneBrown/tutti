import {
  ChangeDetectionStrategy,
  Component,
  computed,
  input,
  linkedSignal,
  signal,
} from '@angular/core';
import { Button } from '../button/button';
import { DescriptionList } from '../description-list/description-list';
import { Fact } from '../fact/fact';
import { List } from '../list/list';
import { ListItem } from '../list-item/list-item';
import { Select } from '../select/select';
import { Switch } from '../switch/switch';
import { TagInput } from '../tag-input/tag-input';
import { Textarea } from '../textarea/textarea';

const tones = ['inherit', 'success', 'warning', 'danger'] as const;
type Tone = (typeof tones)[number];
type Property = 'background' | 'border' | 'text';
type Choice = { id: string; label: string };
type Note = { text: string; tags: readonly string[] };

export interface InspectorItem {
  id: string;
  name: string;
  properties?: readonly { term: string; value: string }[];
  elements?: readonly string[];
  data?:
    | { kind: 'numeric'; samples: readonly number[]; unit?: string; digits?: number }
    | { kind: 'image'; src: string; alt: string };
  annotations?: readonly Note[];
  sets?: readonly (Choice & { conditions: readonly Choice[] })[];
  setId?: string | null;
  enabled?: boolean;
  styles?: readonly ({ conditionId: string | null } & Partial<Record<Property, Tone>>)[];
}

export type InspectorEdit = { id: string } & (
  | ({ kind: 'annotation' } & Note)
  | { kind: 'bind'; setId: string | null }
  | { kind: 'enable'; enabled: boolean }
  | {
      kind: 'style';
      setId: string | null;
      conditionId: string | null;
      property: Property;
      tone: Tone;
    }
);

@Component({
  selector: 'tutti-selection-inspector',
  imports: [Button, DescriptionList, Fact, List, ListItem, Select, Switch, TagInput, Textarea],
  templateUrl: './selection-inspector.html',
  styleUrl: './selection-inspector.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SelectionInspector {
  readonly selection = input.required<InspectorItem | null>();
  readonly save = input.required<(edit: InspectorEdit) => Promise<void>>();

  // Keep the child controls across sample refreshes, but recreate even their private drafts on switch.
  private readonly identity = computed(() =>
    JSON.stringify([this.selection()?.id, this.selection()?.data?.kind]),
  );
  protected readonly session = linkedSignal({
    source: this.identity,
    computation: () => ({
      text: signal(''),
      tags: signal<readonly string[]>([]),
      pending: signal(false),
      failed: signal(false),
      revision: signal(0),
    }),
  });
  protected readonly options = computed(() => [
    { value: '', label: 'None' },
    ...(this.selection()?.sets ?? []).map((set) => ({ value: set.id, label: set.label })),
  ]);
  protected readonly active = computed(() =>
    this.selection()?.sets?.find((set) => set.id === this.selection()?.setId),
  );
  protected readonly rows = computed(() => {
    const item = this.selection();
    return [{ id: null, label: 'Default' }, ...(this.active()?.conditions ?? [])].map((row) => {
      const style = item?.styles?.find((s) => s.conditionId === row.id);
      return {
        ...row,
        cells: (['background', 'border', 'text'] as const).map((property) => {
          const tone = style?.[property] ?? 'inherit';
          return {
            property,
            label: property[0].toUpperCase() + property.slice(1),
            tone,
            next: tones[(tones.indexOf(tone) + 1) % tones.length],
          };
        }),
      };
    });
  });

  protected readonly reading = computed(() => {
    const data = this.selection()?.data;
    if (data?.kind !== 'numeric') return null;
    const values = data.samples.slice(-30);
    const last = values.at(-1);
    const digits = Math.max(0, Math.min(100, data.digits ?? 2));
    const label =
      last != null && Number.isFinite(last)
        ? [last.toFixed(digits), data.unit].filter(Boolean).join(' ')
        : '—';
    if (values.length < 2 || !values.every(Number.isFinite)) return { label, points: '' };
    const min = Math.min(...values),
      max = Math.max(...values);
    const points = values
      .map((v, i) => {
        const y = max === min ? 20 : 36 - 32 * ((v - min) / (max - min));
        return (i * 200) / (values.length - 1) + ',' + y;
      })
      .join(' ');
    return { label, points };
  });

  protected bind(select: Select, event: Event) {
    const field = event.target as HTMLSelectElement;
    const value = field.value;
    const confirmed = this.active()?.id ?? '';
    select.value.set(confirmed);
    field.value = confirmed;
    if (value !== confirmed) void this.submit({ kind: 'bind', setId: value || null });
  }

  protected annotate() {
    const draft = this.session();
    const text = draft.text().trim();
    if (text) void this.submit({ kind: 'annotation', text, tags: [...draft.tags()] });
  }

  protected async submit(change: OmitByKind<InspectorEdit>) {
    const item = this.selection();
    const session = this.session();
    if (!item || session.pending()) return;
    session.pending.set(true);
    session.failed.set(false);
    try {
      await this.save()({ ...change, id: item.id });
      if (change.kind === 'annotation') {
        session.text.set('');
        session.tags.set([]);
        session.revision.update((n) => n + 1);
      }
    } catch {
      session.failed.set(true);
    } finally {
      session.pending.set(false);
    }
  }
}

type OmitByKind<T> = T extends unknown ? Omit<T, 'id'> : never;
