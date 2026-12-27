import { bootstrapApplication } from '@angular/platform-browser';
import { configFor } from './app/app.config';
import { App } from './app/app';
import { registerServiceWorker } from './app/core/register-service-worker';
import { readDevice } from './app/core/this-device';

const device = readDevice(document);

// L2-304: a device on the home network that isn't paired gets only the page for the code.
const started =
  device === 'new'
    ? import('./app/pairing/pair-tablet/pair-tablet').then((m) => bootstrapApplication(m.PairTablet, m.pairingConfig))
    : bootstrapApplication(App, configFor(device));

started
  .then((app) => app.whenStable())
  .then(() => registerServiceWorker(window))
  .catch((err) => console.error(err));
