// Traces to: L2-079 AC10–11
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';

test('both project skill directories ship the same complete create-tutti-jobs package', () => {
  for (const file of ['SKILL.md', 'agents/openai.yaml', 'scripts/workflow.py']) {
    const read = dir => readFileSync(new URL(`../${dir}/skills/create-tutti-jobs/${file}`, import.meta.url));
    const source = read('.agents');
    assert.ok(source.length > 0, file);
    assert.deepEqual(read('.claude'), source, file);
  }
});
