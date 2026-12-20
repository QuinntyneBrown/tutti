// Traces to: design system code block page (preformatted block on the canvas ground, wraps, scrollable
// blocks are focusable; with Copy, a compact Copy button named for what it copies: L2-077 AC4).
import { TestBed } from '@angular/core/testing';
import { CodeBlock } from './code-block';

describe('CodeBlock', () => {
  it('renders the code verbatim in a focusable, labelled pre.output', async () => {
    const fixture = TestBed.createComponent(CodeBlock);
    const code = '14:07:02 Cloned harbourlabs/ledger-api\n14:07:05 claude 2.1.4  ·  model sonnet';
    fixture.componentRef.setInput('code', code);
    fixture.componentRef.setInput('label', 'Agent output');
    await fixture.whenStable();
    const pre = (fixture.nativeElement as HTMLElement).querySelector('pre')!;
    expect(pre.classList).toContain('output');
    expect(pre.textContent).toBe(code);
    expect(pre.getAttribute('tabindex')).toBe('0');
    expect(pre.getAttribute('aria-label')).toBe('Agent output');
  });

  it('with copy, shows a compact Copy named for what it copies, and keeps the lines unwrapped', async () => {
    const writeText = vi.fn(() => Promise.resolve());
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    const fixture = TestBed.createComponent(CodeBlock);
    const code = 'curl --cacert tutti-ca.crt \\\n  https://quinns-mac.local:7443/api/jobs';
    fixture.componentRef.setInput('code', code);
    fixture.componentRef.setInput('label', 'curl command');
    fixture.componentRef.setInput('copy', 'Copy curl command');
    await fixture.whenStable();
    const host = fixture.nativeElement as HTMLElement;
    expect(host.classList).toContain('code-block--copy');
    const button = host.querySelector('.code-block__copy tutti-copy-button button') as HTMLButtonElement;
    expect(button.getAttribute('aria-label')).toBe('Copy curl command');
    expect(host.querySelector('tutti-copy-button')!.classList).toContain('copy-button--compact');
    button.click();
    expect(writeText).toHaveBeenCalledWith(code);
    expect(getComputedStyle(host.querySelector('pre')!).whiteSpace).toBe('pre');
    expect(getComputedStyle(host.querySelector('pre')!).fontVariantLigatures).toBe('none');
  });

  it('without copy, has no Copy button', async () => {
    const fixture = TestBed.createComponent(CodeBlock);
    fixture.componentRef.setInput('code', 'npm test');
    await fixture.whenStable();
    expect((fixture.nativeElement as HTMLElement).querySelector('tutti-copy-button')).toBeNull();
  });
});
