import { Routes } from '@angular/router';
import { FactoryPage } from './factory/factory-page/factory-page';

/**
 * /jobs is the factory page. TODO (not built yet on this branch): /jobs/:id job detail drawer
 * (L2-038), /settings drawer (L2-040) and /welcome (L2-035, guard waits for issue 040) as
 * child/sibling routes.
 */
export const routes: Routes = [
  {
    path: '',
    component: FactoryPage,
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'jobs' },
      { path: 'jobs', title: 'Jobs · Tutti', children: [] },
      { path: 'peers', redirectTo: 'jobs' },
    ],
  },
  { path: '**', redirectTo: 'jobs' },
];
