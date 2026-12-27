import {
  ApplicationConfig,
  ErrorHandler,
  inject,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
} from '@angular/core';
import { provideHttpClient, withInterceptors, withXsrfConfiguration } from '@angular/common/http';
import { PreloadAllModules, provideRouter, withComponentInputBinding, withPreloading } from '@angular/router';
import { pairedRoutes, routes } from './app.routes';
import { InstallStore } from './core/install-app';
import { PairedTablet, unpairedInterceptor } from './core/paired-tablet';
import { StaleBuildReload } from './core/stale-build-reload';
import type { ThisDevice } from './core/this-device';

/** The app for the owner on this computer, or for a tablet they paired: tablet mode and nothing else (L2-304). */
export function configFor(device: Exclude<ThisDevice, 'new'>): ApplicationConfig {
  const paired = device === 'paired';
  return {
    providers: [
      provideBrowserGlobalErrorListeners(),
      // L2-266: listening before the browser fires beforeinstallprompt, whichever page is open.
      provideAppInitializer(() => void inject(InstallStore)),
      // L2-304 AC5: a tablet that was removed notices it.
      paired ? provideAppInitializer(() => void inject(PairedTablet)) : [],
      // 089: lazy routes load right after start-up, so a tab holds their code before any redeploy.
      provideRouter(paired ? pairedRoutes : routes, withComponentInputBinding(), withPreloading(PreloadAllModules)),
      // 089: a chunk that a redeploy removed reloads the page once, onto the new build.
      { provide: ErrorHandler, useClass: StaleBuildReload },
      // L2-047: echo the node's CSRF cookie on mutating requests.
      provideHttpClient(
        withXsrfConfiguration({ cookieName: '__Host-Tutti-CSRF', headerName: 'X-CSRF-Token' }),
        withInterceptors(paired ? [unpairedInterceptor] : []),
      ),
    ],
  };
}

export const appConfig = configFor('owner');
