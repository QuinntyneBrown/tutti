// Traces to: L2-047
import { TestBed } from '@angular/core/testing';
import { HttpClient, HttpXsrfTokenExtractor } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { appConfig } from './app.config';

describe('appConfig HTTP', () => {
  // L2-047: the UI echoes the session's CSRF cookie in X-CSRF-Token on mutating requests.
  it('sends the __Host-Tutti-CSRF cookie value as X-CSRF-Token on POST, not on GET', () => {
    TestBed.configureTestingModule({
      providers: [...appConfig.providers, provideHttpClientTesting()],
    });
    const extractor = TestBed.inject(HttpXsrfTokenExtractor) as unknown as { cookieName: string };
    expect(extractor.cookieName).toBe('__Host-Tutti-CSRF');
    vi.spyOn(TestBed.inject(HttpXsrfTokenExtractor), 'getToken').mockReturnValue('token-123');

    const http = TestBed.inject(HttpClient);
    const httpTesting = TestBed.inject(HttpTestingController);
    http.post('/api/jobs', {}).subscribe();
    http.get('/api/jobs').subscribe();

    expect(
      httpTesting
        .expectOne({ method: 'POST', url: '/api/jobs' })
        .request.headers.get('X-CSRF-Token'),
    ).toBe('token-123');
    expect(
      httpTesting
        .expectOne({ method: 'GET', url: '/api/jobs' })
        .request.headers.has('X-CSRF-Token'),
    ).toBe(false);
    httpTesting.verify();
  });
});
