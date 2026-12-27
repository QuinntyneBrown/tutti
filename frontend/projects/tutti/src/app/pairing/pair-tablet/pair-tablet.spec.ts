// Traces to: L2-304 AC1, AC2 and AC6 (the page that asks for the code)
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { deviceName } from '../device-name';
import { PairTablet } from './pair-tablet';

describe('PairTablet', () => {
  afterEach(() => delete document.documentElement.dataset['density']);

  it('sends six digits only, and says when they are wrong or Tutti can’t be reached', async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const fixture = TestBed.createComponent(PairTablet);
    const http = TestBed.inject(HttpTestingController);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    const input = el.querySelector('input')!;
    const send = async (code: string) => {
      input.value = code;
      input.dispatchEvent(new Event('input'));
      el.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
      await fixture.whenStable();
    };

    await send('48291');
    http.expectNone('/api/pairing');
    expect(input.getAttribute('aria-invalid')).toBe('true');

    await send('482 913');
    const first = http.expectOne('/api/pairing');
    expect(first.request.body.code).toBe('482913');
    first.flush(null, { status: 403, statusText: 'Forbidden' });
    await fixture.whenStable();
    expect(el.textContent).toContain('That code doesn’t work.');

    await send('482914');
    expect(el.textContent).not.toContain('That code doesn’t work.');
    http.expectOne('/api/pairing').error(new ProgressEvent('error'));
    await fixture.whenStable();
    expect(el.querySelector('[role=alert]')?.textContent).toContain('Can’t reach Tutti.');
  });

  it('names the device after what its browser says', () => {
    const name = (userAgent: string, maxTouchPoints = 5) => deviceName({ userAgent, maxTouchPoints });
    expect(name('Mozilla/5.0 (Linux; Android 10; K) AppleWebKit/537.36 Chrome/143.0 Safari/537.36')).toBe('Android tablet');
    expect(name('Mozilla/5.0 (Linux; Android 10; K) AppleWebKit/537.36 Chrome/143.0 Mobile Safari/537.36')).toBe('Android phone');
    expect(name('Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 Version/26.0 Safari/605.1.15')).toBe('iPad');
    expect(name('Mozilla/5.0 (X11; Linux x86_64)')).toBe('Tablet');
  });
});
