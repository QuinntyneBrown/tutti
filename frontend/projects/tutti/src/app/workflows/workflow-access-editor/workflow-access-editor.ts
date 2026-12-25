import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Checkbox } from '@tutti/components';
import { OFFERED_ACCESS_URL, accessKey, type OfferedAccess } from '../../core/job-access';
import type { WorkflowAccess } from '../workflow';

type Kind = keyof WorkflowAccess;
const KINDS: readonly { kind: Kind; label: string }[] = [{ kind: 'folders', label: 'Folder' }];

/** What a step asks for by name (L2-288), from what the computers online offer. A name nobody offers stays, and says so. */
@Component({
  selector: 'app-workflow-access-editor',
  imports: [Checkbox],
  templateUrl: './workflow-access-editor.html',
  styleUrl: './workflow-access-editor.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowAccessEditor {
  readonly access = input<WorkflowAccess>();
  readonly busy = input(false);
  /** A run shows only what its step asked for. */
  readonly fixed = input(false);
  readonly changed = output<WorkflowAccess | undefined>();

  protected readonly offered = httpResource<OfferedAccess>(() => OFFERED_ACCESS_URL);
  protected readonly rows = computed(() => {
    const offered = this.offered.hasValue() ? this.offered.value() : undefined;
    return KINDS.flatMap(({ kind, label }) => {
      const chosen = this.access()?.[kind] ?? [];
      const names = offered?.[kind] ?? [];
      const missing = chosen.filter((c) => !names.some((n) => accessKey(n.name) === accessKey(c)));
      return [
        ...names.map((n) => ({
          kind,
          name: n.name,
          on: chosen.some((c) => accessKey(c) === accessKey(n.name)),
          text: `${label}: ${n.name}`,
          note: 'On ' + n.computers.join(', '),
        })),
        ...missing.map((name) => ({
          kind,
          name,
          on: true,
          text: `${label}: ${name}`,
          note: offered ? 'No computer online offers it.' : '',
        })),
      ].filter((row) => row.on || !this.fixed());
    });
  });

  protected toggle(kind: Kind, name: string, on: boolean): void {
    const rest = (this.access()?.[kind] ?? []).filter((n) => accessKey(n) !== accessKey(name));
    const next: WorkflowAccess = { ...this.access(), [kind]: on ? [...rest, name] : rest };
    for (const { kind } of KINDS) if (!next[kind]?.length) delete next[kind];
    this.changed.emit(Object.keys(next).length ? next : undefined);
  }
}
