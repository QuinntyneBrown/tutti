import { ChangeDetectionStrategy, Component } from '@angular/core';
import { ComputersTable, Icon, JobList, Lockup, StatusDot } from '@tutti/components';
import { COMPUTERS, JOBS, SITE } from '../content';

/**
 * The Tutti app's Factory screen, drawn from the same library parts as the app,
 * always in the dark theme (MP Tutti Site, Landing: AppShot). It is a picture:
 * inert, so its rows take no focus. Numbered markers match the callouts.
 */
@Component({
  selector: 'app-app-shot',
  templateUrl: './app-shot.html',
  styleUrl: './app-shot.scss',
  imports: [ComputersTable, Icon, JobList, Lockup, StatusDot],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AppShot {
  protected readonly site = SITE;
  protected readonly computers = COMPUTERS;
  protected readonly jobs = JOBS;
}
