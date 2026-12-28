// Traces to: L2-312, L2-038, L2-272
import { TestBed } from '@angular/core/testing';
import { ToastService } from '@tutti/components';
import { capabilityName } from './core/job-access';
import { text } from './testing/dom';
import { detail as jobDetail } from './testing/fixtures';
import { renderApp } from './testing/render-app';

function factsOf(el: HTMLElement): Record<string, string> {
  const out: Record<string, string> = {};
  for (const row of el.querySelectorAll('dl > div')) {
    const term = text(row.querySelector('dt'));
    const value = text(row.querySelector('dd'));
    if (term) out[term] = value;
  }
  return out;
}

describe('Job detail model tier and resolved model (L2-312)', () => {
  afterEach(() => {
    TestBed.inject(ToastService).clear();
    document.body.replaceChildren();
  });

  it('shows Model tier and provider/model when present', async () => {
    const app = await renderApp('/jobs/job-tier-1');
    await app.node();
    await app.jobs([]);
    await app.peers([]);
    const detail = jobDetail({
      jobId: 'job-tier-1',
      status: 'Running',
      draft: {
        ...jobDetail().draft,
        modelTier: 'deep-work',
      },
      run: {
        agent: 'claude',
        model: 'Opus',
        session: 'sess-1',
        turns: 3,
      },
    });
    app.pending('/api/jobs/job-tier-1').forEach((r) => r.flush(detail));
    app.pending('/api/jobs/job-tier-1/events').forEach((r) => r.flush([]));
    await app.stable();

    const facts = factsOf(app.el);
    expect(facts['Model tier']).toBe('Deep Work');
    expect(facts['Model']).toBe('claude · Opus');
  });

  it('omits Model tier and Model rows cleanly for legacy jobs without them', async () => {
    const app = await renderApp('/jobs/job-legacy-1');
    await app.node();
    await app.jobs([]);
    await app.peers([]);
    const detail = jobDetail({
      jobId: 'job-legacy-1',
      status: 'Succeeded',
      run: { agent: 'claude', session: 'sess-2' },
    });
    app.pending('/api/jobs/job-legacy-1').forEach((r) => r.flush(detail));
    app.pending('/api/jobs/job-legacy-1/events').forEach((r) => r.flush([]));
    await Promise.resolve();
    app.fixture.detectChanges();
    app.pending('/api/jobs/job-legacy-1/artifacts').forEach((r) => r.flush([]));
    await app.stable();

    const facts = factsOf(app.el);
    expect(facts['Model tier']).toBeUndefined();
    expect(facts['Model']).toBeUndefined();
  });

  it('formats tier capabilities plainly without raw prefixes', () => {
    expect(capabilityName('tier:frontier')).toBe('the Frontier model tier');
    expect(capabilityName('agent:claude:tier:deep-work')).toBe('claude with the Deep Work model tier');
  });
});
