import { inject } from '@angular/core';
import { Route, Routes } from '@angular/router';
import { memberGuard, welcomeGuard } from './core/factory-guards';
import { TabletMode } from './core/tablet-mode';
import { FactoryPage } from './factory/factory-page/factory-page';

/**
 * /welcome is the onboarding page (L2-035) for a computer in no factory; every other route
 * redirects there until it is in one. /jobs is the factory page, with /settings the settings
 * drawer (L2-040) over it, loaded lazily (L2-052). /jobs/:id is the job's own page (L2-038) and
 * /settings/clients and /settings/network the Settings page (L2-059, L2-076), pages of their own.
 * /tablet is tablet mode (L2-297), a second layout of the app for touch.
 */
const workflows = () =>
  import('./workflows/workflow-page/workflow-page').then((m) => m.WorkflowPage);

/** Tablet mode (L2-297): the same jobs and workflows, laid out for touch. */
const tablet: Route = {
  path: 'tablet',
  canActivate: [memberGuard],
  loadChildren: () => import('./tablet/tablet.routes').then((m) => m.tabletRoutes),
};

/** What a paired tablet has (L2-304): tablet mode. A link to the page of a job or run opens its page there. */
export const pairedRoutes: Routes = [
  tablet,
  {
    path: 'welcome',
    title: 'Tutti',
    canActivate: [welcomeGuard],
    loadComponent: () => import('./pairing/no-factory/no-factory').then((m) => m.NoFactory),
  },
  { path: 'jobs/:id', redirectTo: 'tablet/jobs/:id' },
  { path: 'workflows/:id', redirectTo: 'tablet/workflows/:id' },
  { path: '**', redirectTo: 'tablet' },
];

export const routes: Routes = [
  {
    path: 'report-cards',
    title: 'Workflow report cards · Tutti',
    canActivate: [memberGuard],
    loadComponent: () => import('./workflows/report-cards/report-cards').then(m => m.ReportCards),
  },
  {
    path: 'report-cards/:id',
    title: 'Workflow report card · Tutti',
    canActivate: [memberGuard],
    loadComponent: () => import('./workflows/report-cards/report-cards').then(m => m.ReportCards),
  },
  {
    path: 'gantt',
    title: 'Gantt · Tutti',
    canActivate: [memberGuard],
    loadComponent: () => import('./factory/gantt-page/gantt-page').then(m => m.GanttPage),
  },
  {
    path: 'diagnostics',
    title: 'Troubleshoot · Tutti',
    canActivate: [memberGuard],
    loadComponent: () =>
      import('./diagnostics-page/diagnostics-page').then((m) => m.DiagnosticsPage),
  },
  {
    path: 'artifacts', title: 'Artifacts · Tutti', canActivate: [memberGuard],
    loadComponent: () => import('./artifact-library/artifact-library').then(m => m.ArtifactLibrary),
  },
  {
    path: 'workflows',
    title: 'Workflows · Tutti',
    canActivate: [memberGuard],
    loadComponent: () =>
      import('./workflows/workflows-page/workflows-page').then((m) => m.WorkflowsPage),
  },
  {
    path: 'workflows/new',
    title: 'New workflow · Tutti',
    canActivate: [memberGuard],
    loadComponent: workflows,
  },
  {
    path: 'workflows/:id',
    title: 'Workflow · Tutti',
    canActivate: [memberGuard],
    loadComponent: workflows,
  },
  {
    path: 'welcome',
    title: 'Welcome · Tutti',
    canActivate: [welcomeGuard],
    loadComponent: () => import('./welcome/welcome-page/welcome-page').then((m) => m.WelcomePage),
  },
  {
    // The Settings page (L2-059): its own page, not a drawer over the factory page.
    path: 'settings/clients',
    title: 'Clients · Settings · Tutti',
    canActivate: [memberGuard],
    loadComponent: () => import('./settings/clients-page/clients-page').then((m) => m.ClientsPage),
  },
  {
    // The Job access section (L2-288): what jobs on this computer may use.
    path: 'settings/job-access',
    title: 'Job access · Settings · Tutti',
    canActivate: [memberGuard],
    loadComponent: () => import('./settings/job-access-page/job-access-page').then((m) => m.JobAccessPage),
  },
  {
    // The Network section (L2-076): the address client programs use, and who may connect.
    path: 'settings/network',
    title: 'Network · Settings · Tutti',
    canActivate: [memberGuard],
    loadComponent: () => import('./settings/network-page/network-page').then((m) => m.NetworkPage),
  },
  {
    // Full-page master-detail job editor (L2-319): must precede jobs/:id.
    path: 'jobs/editor',
    title: 'Job editor · Tutti',
    canActivate: [memberGuard],
    loadComponent: () => import('./jobs/job-editor-page/job-editor-page').then((m) => m.JobEditorPage),
  },
  {
    path: 'jobs/editor/:templateId',
    title: 'Job editor · Tutti',
    canActivate: [memberGuard],
    loadComponent: () => import('./jobs/job-editor-page/job-editor-page').then((m) => m.JobEditorPage),
  },
  {
    // The job's own page (L2-038): its own page, not a drawer over the factory page.
    path: 'jobs/:id',
    title: 'Job · Tutti',
    canActivate: [memberGuard],
    loadComponent: () => import('./jobs/job-detail/job-detail').then((m) => m.JobDetail),
  },
  tablet,
  {
    path: '',
    component: FactoryPage,
    canActivate: [memberGuard],
    children: [
      // L2-297 AC2: Tutti opens the way this device left it.
      { path: '', pathMatch: 'full', redirectTo: () => (inject(TabletMode).on() ? '/tablet' : '/jobs') },
      { path: 'jobs', title: 'Jobs · Tutti', children: [] },
      {
        path: 'settings',
        title: 'Settings · Tutti',
        loadComponent: () =>
          import('./settings/settings-drawer/settings-drawer').then((m) => m.SettingsDrawer),
      },
      { path: 'peers', redirectTo: 'jobs' },
    ],
  },
  { path: '**', redirectTo: 'jobs' },
];
