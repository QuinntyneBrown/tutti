// Traces to: L2-038 AC1 (new output lines appear), L2-038 AC2 (scrolled up: the panel does not jump to
// the bottom and Jump to latest appears), design system output log page.
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { OutputLine, OutputLog } from './output-log';

const LINE_HEIGHT = 24;
const VIEW = 96;

const lines = (n: number): OutputLine[] =>
  Array.from({ length: n }, (_, i) => ({ time: `14:07:${String(i).padStart(2, '0')}`, text: `line ${i}` }));

/** jsdom has no layout: give the list a fixed view height and a content height from its lines. */
function fakeLayout(list: HTMLElement) {
  let top = 0;
  Object.defineProperty(list, 'clientHeight', { configurable: true, get: () => VIEW });
  Object.defineProperty(list, 'scrollHeight', {
    configurable: true,
    get: () => list.querySelectorAll('.output-log__line').length * LINE_HEIGHT,
  });
  Object.defineProperty(list, 'scrollTop', {
    configurable: true,
    get: () => top,
    set: (v: number) => (top = Math.max(0, Math.min(v, list.scrollHeight - VIEW))),
  });
}

async function render(initial: OutputLine[], streaming = true) {
  const fixture: ComponentFixture<OutputLog> = TestBed.createComponent(OutputLog);
  fixture.componentRef.setInput('heading', 'Live output');
  fixture.componentRef.setInput('meta', "Streaming from Kofi's ThinkPad");
  fixture.componentRef.setInput('streaming', streaming);
  fixture.componentRef.setInput('lines', []);
  await fixture.whenStable();
  const el = fixture.nativeElement as HTMLElement;
  const list = el.querySelector<HTMLElement>('.output-log__lines')!;
  fakeLayout(list);
  fixture.componentRef.setInput('lines', initial);
  await fixture.whenStable();
  const set = async (next: OutputLine[]) => {
    fixture.componentRef.setInput('lines', next);
    await fixture.whenStable();
  };
  const scrollTo = async (top: number) => {
    list.scrollTop = top;
    list.dispatchEvent(new Event('scroll'));
    await fixture.whenStable();
  };
  return { fixture, el, list, set, scrollTo, jump: () => el.querySelector<HTMLButtonElement>('.output-log__jump') };
}

describe('OutputLog', () => {
  it('renders a labelled section with head, timed lines and tones', async () => {
    const { el, set } = await render(lines(2));
    await set([
      { time: '13:52:30', text: 'Wrote docs/design/invoice-export.md', tone: 'strong' },
      { time: '14:18:30', text: 'Passed! - Failed: 0, Passed: 37', tone: 'ok' },
      { time: '14:15:03', text: 'Agent exited with code 1', tone: 'failed' },
    ]);
    const section = el.querySelector('section.output-log')!;
    const title = el.querySelector(`#${section.getAttribute('aria-labelledby')}`)!;
    expect(title.classList).toContain('output-log__title');
    expect(title.textContent).toContain('Live output');
    expect(el.querySelector('.output-log__meta')!.textContent).toContain("Kofi's ThinkPad");
    const rows = el.querySelectorAll('.output-log__line');
    expect(rows).toHaveLength(3);
    expect(rows[0].querySelector('.output-log__time')!.textContent).toBe('13:52:30');
    expect(rows[0].querySelector('.output-log__text')!.classList).toContain('output-log__text--strong');
    expect(rows[1].querySelector('.output-log__text')!.classList).toContain('output-log__text--ok');
    expect(rows[2].querySelector('.output-log__text')!.classList).toContain('output-log__text--failed');
  });

  it('is a focusable ordered list named Agent output, live and with a cursor while streaming', async () => {
    const { el, fixture } = await render(lines(2));
    const list = el.querySelector('ol.output-log__lines')!;
    expect(list.getAttribute('tabindex')).toBe('0');
    expect(list.getAttribute('aria-label')).toBe('Agent output');
    expect(list.getAttribute('aria-live')).toBe('polite');
    expect(el.querySelector('.output-log__cursor[aria-hidden="true"]')).not.toBeNull();
    fixture.componentRef.setInput('streaming', false);
    await fixture.whenStable();
    expect(list.hasAttribute('aria-live')).toBe(false);
    expect(el.querySelector('.output-log__cursor')).toBeNull();
  });

  it('follows new output while at the bottom', async () => {
    const { list, set, jump } = await render(lines(10));
    expect(list.scrollTop).toBe(10 * LINE_HEIGHT - VIEW);
    await set(lines(12));
    expect(list.scrollTop).toBe(12 * LINE_HEIGHT - VIEW);
    expect(jump()).toBeNull();
  });

  it('stays put when scrolled up, shows Jump to latest, and jumps back to following', async () => {
    const { list, set, scrollTo, jump } = await render(lines(10));
    await scrollTo(24);
    await set(lines(14));
    expect(list.scrollTop).toBe(24);
    const button = jump()!;
    expect(button.type).toBe('button');
    expect(button.textContent).toContain('Jump to latest');
    button.click();
    await Promise.resolve();
    expect(list.scrollTop).toBe(14 * LINE_HEIGHT - VIEW);
    await set(lines(15));
    expect(list.scrollTop).toBe(15 * LINE_HEIGHT - VIEW);
    expect(jump()).toBeNull();
  });

  it('hides Jump to latest when the user scrolls back to the bottom', async () => {
    const { list, scrollTo, jump } = await render(lines(10));
    await scrollTo(0);
    expect(jump()).not.toBeNull();
    await scrollTo(list.scrollHeight);
    expect(jump()).toBeNull();
  });

  // L2-038 on the job's page: the log sits in its own bordered box under an h2, as the Job Detail design shows.
  it('can be boxed under a level-2 heading for a page', async () => {
    const fixture = TestBed.createComponent(OutputLog);
    fixture.componentRef.setInput('lines', lines(2));
    fixture.componentRef.setInput('boxed', true);
    fixture.componentRef.setInput('headingLevel', 2);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('.output-log')?.classList).toContain('output-log--boxed');
    const title = el.querySelector('.output-log__title')!;
    expect(title.tagName).toBe('H2');
    expect(el.querySelector('section')?.getAttribute('aria-labelledby')).toBe(title.id);
  });
});
