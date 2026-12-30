import type { Routes } from '@angular/router';
import { TabletGlance } from './tablet-glance/tablet-glance';
import { TabletJob } from './tablet-job/tablet-job';
import { TabletJobs } from './tablet-jobs/tablet-jobs';
import { TabletNewJob } from './tablet-new-job/tablet-new-job';
import { TabletNow } from './tablet-now/tablet-now';
import { TabletPlaces } from './tablet-places/tablet-places';
import { TabletRun } from './tablet-run/tablet-run';
import { TabletSetup } from './tablet-setup/tablet-setup';
import { TabletShell } from './tablet-shell/tablet-shell';
import { TabletWorkflows } from './tablet-workflows/tablet-workflows';

/** Tablet mode (L2-297): five places in one frame, and a view for across the room without it. */
export const tabletRoutes: Routes = [
  {
    path: '',
    component: TabletShell,
    children: [
      { path: 'glance', title: 'Across the room · Tutti', component: TabletGlance },
      {
        path: '',
        component: TabletPlaces,
        children: [
          { path: '', pathMatch: 'full', title: 'Now · Tutti', component: TabletNow },
          {
            path: 'report-cards',
            title: 'Workflow report cards · Tutti',
            data: { tablet: true },
            loadComponent: () => import('../workflows/report-cards/report-cards').then(m => m.ReportCards),
          },
          {
            path: 'report-cards/:id',
            title: 'Workflow report card · Tutti',
            data: { tablet: true },
            loadComponent: () => import('../workflows/report-cards/report-cards').then(m => m.ReportCards),
          },
          { path: 'jobs', title: 'Jobs · Tutti', component: TabletJobs },
          { path: 'jobs/:id', title: 'Job · Tutti', component: TabletJob },
          { path: 'new', title: 'New job · Tutti', component: TabletNewJob },
          { path: 'workflows', title: 'Workflows · Tutti', component: TabletWorkflows },
          { path: 'workflows/:id', title: 'Workflow · Tutti', component: TabletRun },
          { path: 'setup', title: 'Setup · Tutti', component: TabletSetup },
          { path: '**', redirectTo: '/tablet' },
        ],
      },
    ],
  },
];
