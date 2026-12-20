import { Routes } from '@angular/router';
import { memberGuard, welcomeGuard } from './core/factory-guards';
import { FactoryPage } from './factory/factory-page/factory-page';

/**
 * /welcome is the onboarding page (L2-035) for a computer in no factory; every other route
 * redirects there until it is in one. /jobs is the factory page; /jobs/:id draws the job
 * detail drawer (L2-038) and /settings the settings drawer (L2-040) over it, loaded lazily
 * (L2-052). /settings/clients is the Settings page (L2-059), a page of its own.
 */
export const routes: Routes = [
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
    path: '',
    component: FactoryPage,
    canActivate: [memberGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'jobs' },
      {
        path: 'jobs',
        title: 'Jobs · Tutti',
        children: [
          {
            path: ':id',
            title: 'Job · Tutti',
            loadComponent: () => import('./jobs/job-detail/job-detail').then((m) => m.JobDetail),
          },
        ],
      },
      {
        path: 'settings',
        title: 'Settings · Tutti',
        loadComponent: () => import('./settings/settings-drawer/settings-drawer').then((m) => m.SettingsDrawer),
      },
      { path: 'peers', redirectTo: 'jobs' },
    ],
  },
  { path: '**', redirectTo: 'jobs' },
];
