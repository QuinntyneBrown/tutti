import { DOCUMENT, InjectionToken, inject } from '@angular/core';

/**
 * What this browser is to the node (L2-304): the owner's own on this computer, a tablet the owner paired, or a device
 * that isn't paired. The node writes it in the page. Only the node decides what a request may do.
 */
export type ThisDevice = 'owner' | 'paired' | 'new';

export function readDevice(document: Document): ThisDevice {
  const said = document.querySelector<HTMLMetaElement>('meta[name="tutti-device"]')?.content;
  return said === 'paired' || said === 'new' ? said : 'owner';
}

export const THIS_DEVICE = new InjectionToken<ThisDevice>('THIS_DEVICE', {
  providedIn: 'root',
  factory: () => readDevice(inject(DOCUMENT)),
});
