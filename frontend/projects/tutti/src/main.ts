import type { ApplicationRef } from '@angular/core';
import { bootstrapApplication } from '@angular/platform-browser';
import { REFRESH_UI } from '@tutti/components';
import { configFor } from './app/app.config';
import { App } from './app/app';
import { refreshUi } from './app/core/refresh-ui';
import { registerServiceWorker } from './app/core/register-service-worker';
import { readDevice } from './app/core/this-device';

// L2-323: importing the next build prepares it. Only the first page load starts automatically.
export async function mount(): Promise<ApplicationRef> {
  const device = readDevice(document);
  // L2-304: a device on the home network that isn't paired gets only the page for the code.
  if (device === 'new') {
    const pairing = await import('./app/pairing/pair-tablet/pair-tablet');
    return bootstrapApplication(pairing.PairTablet, pairing.pairingConfig);
  }
  const config = configFor(device);
  return bootstrapApplication(App, {
    providers: [...config.providers, { provide: REFRESH_UI, useFactory: () => refreshUi(mount) }],
  });
}

if (!document.querySelector('app-root[ng-version]')) {
  mount()
    .then(app => app.whenStable())
    .then(() => registerServiceWorker(window))
    .catch(err => console.error(err));
}
