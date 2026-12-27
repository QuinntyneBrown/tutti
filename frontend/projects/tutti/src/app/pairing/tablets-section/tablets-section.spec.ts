// Traces to: L2-304 AC1, AC2, AC5 and AC7 (the Tablets part of Settings, Network)
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { TabletsStore } from '../../core/tablets-store';
import { TabletsSection } from './tablets-section';

const IPAD = { id: 'a1', name: 'iPad', pairedAt: '2026-12-27T09:00:00Z', lastUsedAt: null };
const code = () => ({ code: '482913', expiresAt: new Date(Date.now() + 300_000).toISOString() });

async function render(body: object, inputs = { homeNetwork: true, address: 'https://mac.local:7443' as string | null }) {
  TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  const fixture = TestBed.createComponent(TabletsSection);
  fixture.componentRef.setInput('homeNetwork', inputs.homeNetwork);
  fixture.componentRef.setInput('address', inputs.address);
  fixture.detectChanges();
  const http = TestBed.inject(HttpTestingController);
  const el = fixture.nativeElement as HTMLElement;
  const list = async (answer: object) => {
    http.expectOne('/api/node/tablets').flush(answer);
    await fixture.whenStable();
  };
  await list(body);
  const reload = async (answer: object) => {
    TestBed.inject(TabletsStore).load(true);
    await list(answer);
  };
  const button = (name: string) => [...el.querySelectorAll('button')].find((b) => b.textContent?.trim() === name);
  return { fixture, http, el, reload, button };
}

describe('TabletsSection', () => {
  it('shows a code, and then which tablet it paired', async () => {
    const { fixture, http, el, reload, button } = await render({ tablets: [] });
    button('Pair a tablet')!.click();
    http.expectOne({ method: 'POST', url: '/api/node/tablets/code' }).flush(code());
    await fixture.whenStable();
    expect(el.querySelector('tutti-pairing-code')?.textContent).toContain('482 913');

    await reload({ tablets: [IPAD], code: null });
    expect(el.querySelector('tutti-pairing-code')).toBeNull();
    expect(el.querySelector('[role=status]')?.textContent).toBe('iPad is paired.');
    expect(el.querySelector('li')?.textContent).toContain('Paired 27 December 2026 · not used yet');
  });

  it('says when a code ended without a tablet, but not when the owner cancelled it', async () => {
    const { fixture, http, el, reload, button } = await render({ tablets: [IPAD], code: code() });
    await reload({ tablets: [IPAD] });
    expect(el.querySelector('[role=status]')?.textContent).toBe('The code no longer works. Make a new one.');

    await reload({ tablets: [IPAD], code: code() });
    TestBed.inject(TabletsStore).news.set(null);
    button('Cancel')!.click();
    http.expectOne({ method: 'DELETE', url: '/api/node/tablets/code' }).flush(null);
    await fixture.whenStable();
    await reload({ tablets: [IPAD] });
    expect(el.querySelector('[role=status]')?.textContent).toBe('');
  });

  it('offers no code while a tablet could not connect', async () => {
    const off = await render({ tablets: [IPAD] }, { homeNetwork: false, address: 'https://mac.local:7443' });
    expect(off.el.textContent).toContain('Turn on Home network first.');
    expect(off.button('Pair a tablet')).toBeUndefined();
    expect(off.button('Remove')).toBeDefined();
    off.fixture.componentRef.setInput('homeNetwork', true);
    off.fixture.componentRef.setInput('address', null);
    await off.fixture.whenStable();
    expect(off.el.textContent).toContain('This computer isn\'t on a network');
  });
});
