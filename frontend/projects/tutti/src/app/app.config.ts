import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideHttpClient, withXsrfConfiguration } from '@angular/common/http';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { routes } from './app.routes';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes, withComponentInputBinding()),
    // L2-047: echo the node's CSRF cookie on mutating requests.
    provideHttpClient(
      withXsrfConfiguration({ cookieName: '__Host-Tutti-CSRF', headerName: 'X-CSRF-Token' }),
    ),
  ],
};
