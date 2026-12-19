// Traces to: design system code block page (preformatted block on the canvas ground, wraps, scrollable
// blocks are focusable).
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
});
