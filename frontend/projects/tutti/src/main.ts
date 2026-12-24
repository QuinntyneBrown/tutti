import { bootstrapApplication } from '@angular/platform-browser';
import { appConfig } from './app/app.config';
import { App } from './app/app';
import { registerServiceWorker } from './app/core/register-service-worker';

bootstrapApplication(App, appConfig)
  .then((app) => app.whenStable())
  .then(() => registerServiceWorker(window))
  .catch((err) => console.error(err));
