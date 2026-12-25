import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, viewChild } from '@angular/core';
import { Router } from '@angular/router';
import {
  Button,
  InlineMessage,
  SettingsLayout,
  Skeleton,
  type SettingsNavigateEvent,
} from '@tutti/components';
import { FactoryStore } from '../../core/factory-store';
import { JOB_ACCESS_URL, type JobAccess } from '../../core/job-access';
import { agentName } from '../../core/job-view';
import { NodeInfoStore } from '../../core/node-info';
import { AccessPanel } from '../access-panel/access-panel';
import { FolderDialog } from '../folder-dialog/folder-dialog';
import { SignInDialog } from '../sign-in-dialog/sign-in-dialog';
import { ToolServerDialog } from '../tool-server-dialog/tool-server-dialog';
import { SETTINGS_SECTIONS, backToJobs, goToSection } from '../settings-sections';

const when = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' });

/** The Job access section of Settings: what jobs on this computer may use, if their step asks for it (L2-288). */
@Component({
  selector: 'app-job-access-page',
  imports: [
    AccessPanel,
    Button,
    FolderDialog,
    InlineMessage,
    SettingsLayout,
    SignInDialog,
    Skeleton,
    ToolServerDialog,
  ],
  templateUrl: './job-access-page.html',
  styleUrl: './job-access-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class JobAccessPage {
  private readonly router = inject(Router);
  private readonly factory = inject(FactoryStore);
  private readonly node = inject(NodeInfoStore);
  private readonly folderDialog = viewChild.required(FolderDialog);
  private readonly signInDialog = viewChild.required(SignInDialog);
  private readonly toolServerDialog = viewChild.required(ToolServerDialog);

  protected readonly sections = SETTINGS_SECTIONS;
  protected readonly factoryName = computed(
    () => this.factory.factory()?.name ?? this.node.node()?.name ?? null,
  );
  protected readonly access = httpResource<JobAccess>(() => JOB_ACCESS_URL);
  protected readonly folders = computed(() =>
    (this.access.hasValue() ? this.access.value().folders : []).map((f) => ({
      name: f.name,
      detail: `${f.path} · ${f.access === 'write' ? 'Read and write' : 'Read only: jobs get a copy'}`,
    })),
  );

  protected readonly signIns = computed(() =>
    (this.access.hasValue() ? this.access.value().signIns : []).map((s) => ({
      name: s.name,
      detail: [
        s.variables.join(', '),
        s.workflows.map((w) => w.title).join(', ') || 'No workflow may use it',
        s.uses.length ? `Last used ${when.format(new Date(s.uses[0].at))}` : 'Not used yet',
      ].join(' · '),
    })),
  );
  protected readonly signInNames = computed(() => this.signIns().map((s) => s.name));
  protected readonly toolServers = computed(() =>
    (this.access.hasValue() ? this.access.value().toolServers : []).map((s) => ({
      name: s.name,
      detail: [
        s.target,
        ...(s.signIn ? [`Signs in with ${s.signIn}`] : []),
        ...(s.tools === null ? [] : [`${s.tools} ${s.tools === 1 ? 'tool' : 'tools'}`]),
      ].join(' · '),
    })),
  );
  /** L2-290 AC6: Tutti never changes an owner's own arguments, so it can't name a server in them. */
  protected readonly withoutTools = computed(() =>
    (this.access.hasValue() ? this.access.value().toolAgents : [])
      .filter((a) => !a.supported)
      .map((a) => agentName(a.name))
      .join(', '),
  );
  protected readonly workflows = computed(() =>
    this.access.hasValue() ? this.access.value().workflows : [],
  );

  protected openSignIn(name?: string): void {
    this.signInDialog().show(this.access.value()?.signIns.find((s) => s.name === name) ?? null);
  }

  protected openToolServer(name?: string): void {
    this.toolServerDialog().show(
      this.access.value()?.toolServers.find((s) => s.name === name) ?? null,
    );
  }

  protected openFolder(name?: string): void {
    this.folderDialog().show(this.access.value()?.folders.find((f) => f.name === name) ?? null);
  }

  protected go(event: SettingsNavigateEvent): void {
    goToSection(this.router, event);
  }

  protected back(event: MouseEvent): void {
    backToJobs(this.router, event);
  }
}
