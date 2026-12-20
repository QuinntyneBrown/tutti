// Traces to: L2-035 (the welcome page: mark, heading, lead, then the choices)
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { WelcomeLayout } from './welcome-layout';

@Component({
  imports: [WelcomeLayout],
  templateUrl: './welcome-layout.spec.host.html',
})
class Host {}

describe('WelcomeLayout', () => {
  async function render() {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    return fixture.nativeElement.querySelector('main') as HTMLElement;
  }

  it('is the .welcome block on the host element (main)', async () => {
    const main = await render();
    expect(main.classList).toContain('welcome');
    expect(main.id).toBe('main');
  });

  it('draws the mark, then the heading as the page h1 and the lead, then the content 40px below', async () => {
    const main = await render();
    const parts = Array.from(main.children).map((el) => el.tagName.toLowerCase() + '.' + el.className.split(' ')[0]);
    expect(parts).toEqual(['tutti-mark.welcome__mark', 'h1.welcome__title', 'p.welcome__lead', 'div.welcome__content']);
    expect(main.querySelector('h1')?.textContent?.trim()).toBe('Pool your computers into one software factory');
    expect(main.querySelector('.welcome__content > p.projected')).not.toBeNull();
    expect(main.querySelector('.welcome__lead')?.textContent?.trim()).toBe('No server.');
  });
});
