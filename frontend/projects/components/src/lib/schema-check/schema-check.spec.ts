// Traces to: L2-066 AC6 (the Output schema section), the design system's Schema check page
import { TestBed } from '@angular/core/testing';
import { SchemaCheck, SchemaCheckState } from './schema-check';

async function render(state: SchemaCheckState, schema: string | null = 'spec v3', problems: string[] = []) {
  const fixture = TestBed.createComponent(SchemaCheck);
  fixture.componentRef.setInput('state', state);
  fixture.componentRef.setInput('schema', schema);
  fixture.componentRef.setInput('problems', problems);
  fixture.componentRef.setInput('headingId', 'schema-title');
  await fixture.whenStable();
  const root = fixture.nativeElement as HTMLElement;
  const text = (selector: string) => root.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim();
  return { root, text };
}

describe('SchemaCheck', () => {
  it('is a section labelled by its Output schema heading', async () => {
    const { root } = await render('none');
    const section = root.querySelector('section')!;
    expect(section.getAttribute('aria-labelledby')).toBe('schema-title');
    expect(root.querySelector('h2#schema-title')?.textContent).toBe('Output schema');
  });

  it('says the output is not checked when no schema was asked for, with no state', async () => {
    const { root, text } = await render('none', null);
    expect(text('.schema-check__text')).toBe("No schema was asked for, so the output isn't checked.");
    expect(root.querySelector('.schema-check__state')).toBeNull();
  });

  it('names the schema in mono while the job has not finished', async () => {
    const { text } = await render('waiting', 'invoice-export v1');
    expect(text('.schema-check__state')).toBe('Not checked yet');
    expect(text('.schema-check__text')).toBe('The output is checked against invoice-export v1 when the job finishes.');
    expect(text('.schema-check__name')).toBe('invoice-export v1');
  });

  it('says "the schema" when the schema has no title', async () => {
    const { root, text } = await render('matched', null);
    expect(text('.schema-check__text')).toBe('The output matched the schema.');
    expect(root.querySelector('.schema-check__name')).toBeNull();
  });

  it('marks a match in OK ink with a check', async () => {
    const { root, text } = await render('matched', 'design-doc v1');
    expect(text('.schema-check__state')).toBe('Matched');
    expect(root.querySelector('.schema-check__state--matched')).not.toBeNull();
    expect(root.querySelector('tutti-icon.schema-check__icon--ok svg')?.getAttribute('aria-hidden')).toBe('true');
  });

  it("lists each reason a mismatch didn't match", async () => {
    const reasons = ['acceptance_criteria is missing; the schema requires it.', 'priority is "urgent"; the schema allows low, normal or high.'];
    const { root, text } = await render('mismatched', 'spec v3', reasons);
    expect(text('.schema-check__state')).toBe("Didn't match");
    expect(text('.schema-check__text')).toBe("The output didn't match spec v3. The client still gets it, marked as not matching.");
    const list = root.querySelector('ul.schema-check__problems')!;
    expect(list.getAttribute('aria-label')).toBe("Why it didn't match");
    expect([...list.querySelectorAll('li')].map((li) => li.textContent?.trim())).toEqual(reasons);
    expect(list.querySelectorAll('tutti-icon.schema-check__icon--failed')).toHaveLength(2);
  });

  it('says a job that ended without output was not checked', async () => {
    const { text } = await render('unchecked', 'spec v3');
    expect(text('.schema-check__state')).toBe('Not checked');
    expect(text('.schema-check__text')).toBe('The job ended without output to check against spec v3.');
  });
});
