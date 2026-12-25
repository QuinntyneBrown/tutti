import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Checkbox } from '@tutti/components';
import {
  OFFERED_ACCESS_URL,
  accessKey,
  type OfferedAccess,
  type OfferedName,
} from '../../core/job-access';
import type { WorkflowAccess } from '../workflow';

type Kind = keyof WorkflowAccess;
const KINDS: readonly { kind: Kind; label: string }[] = [
  { kind: 'folders', label: 'Folder' },
  { kind: 'signIns', label: 'Sign-in' },
  { kind: 'toolServers', label: 'Tool server' },
];

/** What a step asks for by name (L2-288 to L2-290), from what the computers online offer. A name nobody offers stays, and says so. */
@Component({
  selector: 'app-workflow-access-editor',
  imports: [Checkbox],
  templateUrl: './workflow-access-editor.html',
  styleUrl: './workflow-access-editor.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowAccessEditor {
  readonly access = input<WorkflowAccess>();
  /** The saved workflow, if it is one: a sign-in is only for those that Settings allow. */
  readonly workflow = input<string | null>();
  readonly busy = input(false);
  /** A run shows only what its step asked for. */
  readonly fixed = input(false);
  readonly changed = output<WorkflowAccess | undefined>();

  protected readonly offered = httpResource<OfferedAccess>(() => ({
    url: OFFERED_ACCESS_URL,
    ...(this.workflow() && { params: { workflow: this.workflow()! } }),
  }));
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
          note:
            kind === 'signIns' && !this.fixed()
              ? this.permission(n)
              : 'On ' + n.computers.join(', '),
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

  private permission(offered: OfferedName): string {
    if (!this.workflow()) return 'Save the workflow, then allow it in Settings, under Job access.';
    return this.offered.value()?.allowed?.includes(accessKey(offered.name))
      ? 'On ' + offered.computers.join(', ')
      : 'Not allowed for this workflow. Change it in Settings, under Job access.';
  }

  protected toggle(kind: Kind, name: string, on: boolean): void {
    const rest = (this.access()?.[kind] ?? []).filter((n) => accessKey(n) !== accessKey(name));
    const { folders, signIns, toolServers } = this.access() ?? {};
    const next: WorkflowAccess = {
      folders,
      signIns,
      toolServers,
      [kind]: on ? [...rest, name] : rest,
    };
    for (const { kind } of KINDS) if (!next[kind]?.length) delete next[kind];
    this.changed.emit(Object.keys(next).length ? next : undefined);
  }
}
