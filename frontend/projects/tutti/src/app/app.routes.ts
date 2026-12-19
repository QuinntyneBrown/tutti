import { Routes } from '@angular/router';
import { FactoryPage } from './factory/factory-page/factory-page';

/**
 * /jobs is the factory page; /jobs/:id draws the job detail drawer over it (L2-038), loaded
 * lazily (L2-052). TODO (not built yet on this branch): the /settings drawer (L2-040) and
 * /welcome (L2-035, guard waits for issue 040).
 */
export const routes: Routes = [
  {
    path: '',
    component: FactoryPage,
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
      { path: 'peers', redirectTo: 'jobs' },
    ],
  },
  { path: '**', redirectTo: 'jobs' },
];
