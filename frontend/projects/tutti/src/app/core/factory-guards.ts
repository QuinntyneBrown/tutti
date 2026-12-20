import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { FactoryStore } from './factory-store';

/** L2-035 AC1: every factory route redirects to /welcome when this computer is in no factory. */
export const memberGuard: CanActivateFn = async () => {
  const router = inject(Router);
  return (await inject(FactoryStore).ready()) === 'none' ? router.parseUrl('/welcome') : true;
};

/**
 * /welcome is for computers in no factory; members go to their factory page, except one whose
 * secret changed (L2-007 AC3), which rejoins there with a new join code.
 */
export const welcomeGuard: CanActivateFn = async () => {
  const router = inject(Router);
  const store = inject(FactoryStore);
  const membership = await store.ready();
  return membership === 'member' && store.factory()?.status !== 'secret-changed' ? router.parseUrl('/jobs') : true;
};
