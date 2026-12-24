import {
  ApplicationConfig,
  ErrorHandler,
  inject,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
} from '@angular/core';
import { provideHttpClient, withXsrfConfiguration } from '@angular/common/http';
import { PreloadAllModules, provideRouter, withComponentInputBinding, withPreloading } from '@angular/router';
import { routes } from './app.routes';
import { InstallStore } from './core/install-app';
import { StaleBuildReload } from './core/stale-build-reload';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    // L2-266: listening before the browser fires beforeinstallprompt, whichever page is open.
    provideAppInitializer(() => void inject(InstallStore)),
    // 089: lazy routes load right after start-up, so a tab holds their code before any redeploy.
    provideRouter(routes, withComponentInputBinding(), withPreloading(PreloadAllModules)),
    // 089: a chunk that a redeploy removed reloads the page once, onto the new build.
    { provide: ErrorHandler, useClass: StaleBuildReload },
    // L2-047: echo the node's CSRF cookie on mutating requests.
    provideHttpClient(
      withXsrfConfiguration({ cookieName: '__Host-Tutti-CSRF', headerName: 'X-CSRF-Token' }),
    ),
  ],
};
