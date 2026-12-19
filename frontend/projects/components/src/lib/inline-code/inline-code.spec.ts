// Traces to: design system code block page (inline code: raised ground, 4px radius, mono).
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { InlineCode } from './inline-code';

@Component({ imports: [InlineCode], templateUrl: './inline-code.spec.host.html' })
class Host {}

describe('InlineCode', () => {
  it('is a native code element with the code block class', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const code = (fixture.nativeElement as HTMLElement).querySelector('code')!;
    expect(code.classList).toContain('code');
    expect(code.textContent).toBe('npm run issues');
  });
});
