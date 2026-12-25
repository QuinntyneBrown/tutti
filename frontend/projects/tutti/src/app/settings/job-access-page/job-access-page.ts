import { httpResource } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, viewChild } from '@angular/core';
import { Router } from '@angular/router';
import { Button, InlineMessage, SettingsLayout, Skeleton, type SettingsNavigateEvent } from '@tutti/components';
import { FactoryStore } from '../../core/factory-store';
import { JOB_ACCESS_URL, type JobAccess } from '../../core/job-access';
import { NodeInfoStore } from '../../core/node-info';
import { AccessPanel } from '../access-panel/access-panel';
import { FolderDialog } from '../folder-dialog/folder-dialog';
import { SETTINGS_SECTIONS, backToJobs, goToSection } from '../settings-sections';

/** The Job access section of Settings: what jobs on this computer may use, if their step asks for it (L2-288). */
@Component({
  selector: 'app-job-access-page',
  imports: [AccessPanel, Button, FolderDialog, InlineMessage, SettingsLayout, Skeleton],
  templateUrl: './job-access-page.html',
  styleUrl: './job-access-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class JobAccessPage {
  private readonly router = inject(Router);
  private readonly factory = inject(FactoryStore);
  private readonly node = inject(NodeInfoStore);
  private readonly folderDialog = viewChild.required(FolderDialog);

  protected readonly sections = SETTINGS_SECTIONS;
  protected readonly factoryName = computed(() => this.factory.factory()?.name ?? this.node.node()?.name ?? null);
  protected readonly access = httpResource<JobAccess>(() => JOB_ACCESS_URL);
  protected readonly folders = computed(() =>
    (this.access.hasValue() ? this.access.value().folders : []).map((f) => ({
      name: f.name,
      detail: `${f.path} · ${f.access === 'write' ? 'Read and write' : 'Read only: jobs get a copy'}`,
    })),
  );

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
