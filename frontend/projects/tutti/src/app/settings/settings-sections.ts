import type { Router } from '@angular/router';
import type { SettingsNavigateEvent, SettingsSectionLink } from '@tutti/components';

/** The Settings page's sections (L2-059): Clients, Job access (L2-288) and Network (L2-076). */
export const SETTINGS_SECTIONS: readonly SettingsSectionLink[] = [
  { id: 'clients', label: 'Clients', hint: 'Tokens for programs that send jobs', icon: 'plug', href: '/settings/clients' },
  { id: 'job-access', label: 'Job access', hint: 'Folders and sign-ins for jobs', icon: 'folder-lock', href: '/settings/job-access' },
  { id: 'network', label: 'Network', hint: 'Address and certificate', icon: 'network', href: '/settings/network' },
];

/** Routes a section link in the app, unless the owner asked for a new tab or window. */
export function goToSection(router: Router, event: SettingsNavigateEvent): void {
  if (event.event.metaKey || event.event.ctrlKey || event.event.shiftKey) return;
  event.event.preventDefault();
  void router.navigateByUrl(event.section.href);
}

/** "Back to <factory>": the factory page, routed in the app. */
export function backToJobs(router: Router, event: MouseEvent): void {
  if (event.metaKey || event.ctrlKey || event.shiftKey) return;
  event.preventDefault();
  void router.navigateByUrl('/jobs');
}
