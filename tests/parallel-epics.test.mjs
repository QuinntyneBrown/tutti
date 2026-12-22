// Traces to L2-093 AC7–10. Exercise the JavaScript carried in the portable workflow.
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { mkdirSync, mkdtempSync, writeFileSync, rmSync, readFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { spawnSync } from 'node:child_process';
import { makeWorkflow, plan } from '../docs/workflows/parallel-epics.mjs';

function issue(id, { epic = false, parent, after = [], completed = false } = {}) {
  return ['docs/issues/' + id + '-test.md', [
    '# ' + id + ' — Test', '',
    '**Status:** ' + (completed ? 'Completed' : 'Open') + ' · **Type:** ' + (epic ? 'Epic' : 'Slice'),
    parent ? '- Parent epic [' + parent + ' — Work](project.md).' : '',
    after.length ? '- Depends on ' + after.map(n => '[' + n + '](' + n + '-test.md)').join(', ') + '.' : '',
  ].join('\r\n')];
}
const issues = [
  issue(1, { epic: true }), issue(2, { parent: 1, after: [7, 8, 10] }), issue(3, { parent: 1 }),
  issue(5, { epic: true }), issue(6, { parent: 5 }), issue(7, { parent: 5, after: [6] }),
  issue(8, { parent: 5 }), issue(9, { parent: 5 }), issue(10, { completed: true }),
];
test('epic selection includes only open prerequisites and preserves a fork and join', () => {
  const graph = plan(issues, '001').tasks;
  assert.deepEqual(graph.map(t => [t.id, t.after]), [[6, []], [7, [6]], [8, []], [2, [7, 8]], [3, []]]);
  assert.match(graph[3].prompt, /docs\/issues\/2-test\.md/);
  assert.match(graph[3].prompt, /7, 8/);
  assert.deepEqual(plan(issues, '1, 5'), plan(issues, 'all'));
  assert.deepEqual(plan([issue(1, {completed: true})], 'all'), {tasks: []});
});
test('missing, duplicate, cyclic, invalid and ambiguous records fail closed', () => {
  assert.throws(() => plan(issues, '006'), /epic/i);
  assert.throws(() => plan([issue(1, { after: [2] })], 'all'), /missing/i);
  assert.throws(() => plan([issue(1), issue(1)], 'all'), /duplicate/i);
  assert.throws(() => plan([issue(1, { after: [2] }), issue(2, { after: [1] })], 'all'), /cycle/i);
  assert.throws(() => plan([issue(1, { after: [2, 2] }), issue(2)], 'all'), /duplicate/i);
  const [path, body] = issue(1);
  assert.throws(() => plan([[path, body + '\n- Depends on typo']], 'all'), /depends/i);
  assert.throws(() => plan([[path, body.replace('Open', 'unknown')]], 'all'), /status/i);
});
test('the published template reproduces the same plan in a clean checkout', t => {
  const workflow = JSON.parse(readFileSync(new URL('../docs/workflows/parallel-epics.workflow.json', import.meta.url)));
  assert.deepEqual(workflow, makeWorkflow());
  const card = workflow.definition.cards[0];
  assert.equal(card.generation, 'review');
  assert.match(card.prompt, /^@issue-graph\n/);
  assert.equal(card.pushBranch, false);
  assert.ok(card.prompt.startsWith('@issue-graph\n@quality-gate\n'));
  assert.ok(card.prompt.includes('@review-issue\n{{Review}}\n@verify-integration\n{{Integration}}\n@each-issue'));

  const dir = mkdtempSync(join(tmpdir(), 'tutti-plan-'));
  t.after(() => rmSync(dir, {recursive: true, force: true}));
  const output = join(dir, 'plan.json');
  const script = card.prompt.split('--- planner ---\n')[1].split('\n--- end ---')[0];
  mkdirSync(join(dir, 'docs/issues'), { recursive: true });
  for (const [path, body] of issues) writeFileSync(join(dir, path), body);
  const run = spawnSync(process.execPath, ['--input-type=module', '-', 'docs/issues', '001'], {
    input: script, cwd: dir, env: { ...process.env, TUTTI_OUTPUT_FILE: output }, encoding: 'utf8',
  });
  assert.equal(run.status, 0, run.stderr);
  assert.deepEqual(JSON.parse(readFileSync(output)), plan(issues, '1'));
});
