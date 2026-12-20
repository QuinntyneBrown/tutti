// Traces to: L2-059 (the Settings page with its sections), the design system's Settings layout page
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { SettingsLayout, type SettingsNavigateEvent, type SettingsSectionLink } from './settings-layout';

@Component({
  imports: [SettingsLayout],
  templateUrl: './settings-layout.spec.host.html',
})
class Host {
  readonly sections: SettingsSectionLink[] = [
    { id: 'clients', label: 'Clients', hint: 'Tokens for programs that send jobs', icon: 'plug', href: '/settings/clients' },
    { id: 'network', label: 'Network', hint: 'Address and certificate', icon: 'network', href: '/settings/network' },
  ];
  navigated: string[] = [];
  backs = 0;
  onNavigate(e: SettingsNavigateEvent) {
    e.event.preventDefault();
    this.navigated.push(e.section.id);
  }
  onBack(e: MouseEvent) {
    e.preventDefault();
    this.backs++;
  }
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  return { fixture, root: fixture.nativeElement as HTMLElement };
}

describe('SettingsLayout', () => {
  it("heads the page with the current section's name, its description, actions and content", async () => {
    const { root } = await render();
    const h1 = root.querySelector('h1')!;
    expect(h1.id).toBe('settings-title');
    expect(h1.textContent?.trim()).toBe('Clients');
    expect(root.querySelector('.settings-layout__description')?.textContent?.trim()).toBe('Programs that send jobs to Studio.');
    expect(root.querySelector('.settings-layout__actions button')?.textContent?.trim()).toBe('New client');
    expect(root.querySelector('main .host-content')?.textContent).toBe('Clients table');
  });

  it('links each section in the side nav and the tabs, marking the current one', async () => {
    const { root } = await render();
    const navs = root.querySelectorAll('nav[aria-label="Settings sections"]');
    expect(navs.length).toBe(2);
    for (const nav of Array.from(navs)) {
      const links = Array.from(nav.querySelectorAll('a')) as HTMLAnchorElement[];
      expect(links.map((a) => a.getAttribute('href'))).toEqual(['/settings/clients', '/settings/network']);
      expect(links.map((a) => a.getAttribute('aria-current'))).toEqual(['page', null]);
    }
    expect(root.querySelector('.settings-layout__nav-hint')?.textContent).toBe('Tokens for programs that send jobs');
  });

  it('lets the app route section and back links', async () => {
    const { fixture, root } = await render();
    (root.querySelectorAll('.settings-layout__tab')[1] as HTMLAnchorElement).click();
    const back = root.querySelector('.settings-layout__back') as HTMLAnchorElement;
    expect(back.textContent?.replace(/\s+/g, ' ').trim()).toBe('Back to Studio');
    back.click();
    expect(fixture.componentInstance.navigated).toEqual(['network']);
    expect(fixture.componentInstance.backs).toBe(1);
  });
});
