// Traces to: L2-266 AC3: registration only in a secure context, and a failure leaves the app as before.
import { registerServiceWorker } from './core/register-service-worker';

describe('registerServiceWorker', () => {
  const view = (isSecureContext: boolean, register?: unknown) =>
    ({ isSecureContext, navigator: register ? { serviceWorker: { register } } : {} }) as unknown as Window;

  it('registers /sw.js for the whole app without the HTTP cache', async () => {
    const register = vi.fn().mockResolvedValue({});
    await registerServiceWorker(view(true, register));
    expect(register).toHaveBeenCalledWith('/sw.js', { scope: '/', updateViaCache: 'none' });
  });

  it('does nothing outside a secure context or without service workers', async () => {
    const register = vi.fn();
    await registerServiceWorker(view(false, register));
    await registerServiceWorker(view(true));
    expect(register).not.toHaveBeenCalled();
  });

  it('keeps a failed registration to itself', async () => {
    await expect(registerServiceWorker(view(true, vi.fn().mockRejectedValue(new Error('no'))))).resolves.toBeUndefined();
  });
});
