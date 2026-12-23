import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { NewJobDialog } from './jobs/new-job-dialog/new-job-dialog';
import { buttonNamed, renderApp } from './testing/render-app';
import { control, dialogTitled, field, text, type } from './testing/dom';

const SETTINGS = {
  name: "Ada's MacBook Pro",
  accepting: false,
  slots: 2,
  kinds: ['spec', 'design', 'implement', 'test', 'review'],
  labels: ['label:large-disk'],
  agents: [{ name: 'claude', defaultModel: 'sonnet', timeoutSeconds: 1800 }],
};

describe('GitHub repository suggestions', () => {
  afterEach(() => {
    localStorage.removeItem('tutti.githubOwner');
    document.body.replaceChildren();
  });

  async function newJob() {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    const fixture = TestBed.createComponent(NewJobDialog);
    const el: HTMLElement = fixture.nativeElement;
    document.body.appendChild(el);
    fixture.componentRef.setInput('open', true);
    fixture.autoDetectChanges();
    await fixture.whenStable();
    buttonNamed(el, 'More options').click();
    await fixture.whenStable();
    return { el, fixture, http: TestBed.inject(HttpTestingController) };
  }

  // L2-256 AC1
  it('validates and saves the GitHub username for this browser', async () => {
    const app = await renderApp('/settings');
    await app.node();
    await app.jobs();
    await app.peers();
    app.pending('/api/node/settings')[0].flush(SETTINGS);
    await app.stable();
    const drawer = dialogTitled('This computer')!;
    const owner = control(drawer, 'GitHub username');
    expect(owner.value).toBe('QuinntyneBrown');
    type(owner, 'team/repo');
    buttonNamed(drawer, 'Save').click();
    await app.stable();
    expect(owner.getAttribute('aria-invalid')).toBe('true');
    type(owner, 'studio');
    buttonNamed(drawer, 'Save').click();
    await app.stable();
    app.pending('/api/node/settings', 'PUT')[0].flush(SETTINGS);
    await app.stable();
    expect(localStorage.getItem('tutti.githubOwner')).toBe('studio');
  });

  // L2-256 AC1–4
  it('filters later GitHub pages and keeps free entry on Escape', async () => {
    localStorage.setItem('tutti.githubOwner', 'studio');
    const { el, fixture, http } = await newJob();
    const input = control<HTMLInputElement>(el, 'Repository address');
    const key = (key: string) => input.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true }));
    input.focus();
    await fixture.whenStable();
    expect(input.getAttribute('role')).toBe('combobox');
    http.expectOne('/api/github/repositories?owner=studio').flush({ names: ['studio/web'], next: 'abc' });
    type(input, 'TUT');
    http.expectOne('/api/github/repositories?owner=studio&after=abc').flush({ names: ['studio/tutti'] });
    await fixture.whenStable();
    expect(text(field(el, 'Repository address').querySelector('[role=option]'))).toBe('studio/tutti');
    key('Escape');
    await fixture.whenStable();
    expect(input.value).toBe('TUT');
    expect(input.getAttribute('aria-expanded')).toBe('false');
    key('ArrowDown');
    key('Enter');
    await fixture.whenStable();
    expect(input.value).toBe('https://github.com/studio/tutti.git');
  });

  // L2-256 AC4
  it('preserves a manual address during a failed lookup and retries on focus', async () => {
    const { el, fixture, http } = await newJob();
    const input = control<HTMLInputElement>(el, 'Repository address');
    const url = '/api/github/repositories?owner=QuinntyneBrown';
    input.focus();
    type(input, 'git@other.example:team/repo.git');
    await fixture.whenStable();
    expect(text(el)).toContain('Loading repositories');
    http.expectOne(url).flush(null, { status: 503, statusText: 'Unavailable' });
    await fixture.whenStable();
    expect(text(el)).toContain('Repositories unavailable');
    expect(input.value).toBe('git@other.example:team/repo.git');
    input.blur();
    input.focus();
    http.expectOne(url).flush({ names: [] });
    await fixture.whenStable();
    expect(input.value).toBe('git@other.example:team/repo.git');
  });
});
