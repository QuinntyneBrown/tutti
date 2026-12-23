// Traces to L2-252 AC1–2. Exercise the real entry point with a recording test host.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { writeFileSync, mkdtempSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

const claim = 'Tutti.Acceptance.ClaimStaggerTests.A_new_job_draws_one_claim_intent_when_eight_nodes_are_free';
const rotation = 'Tutti.Acceptance.RotateSecretTests.A_rotation_reaches_every_online_member_and_later_traffic_uses_the_new_key';

function run(t, args, status) {
  const dir = mkdtempSync(join(tmpdir(), 'runner-'));
  t.after(() => rmSync(dir, { recursive: true, force: true }));
  writeFileSync(join(dir, 'host.cjs'), `
    require('node:child_process').spawnSync = (cmd, args) => {
      console.log('HOST ' + JSON.stringify([cmd, ...args]));
      return { status: ${status} };
    };
    require('node:module').syncBuiltinESMExports();
  `);
  return spawnSync(process.execPath, ['--require', join(dir, 'host.cjs'), 'scripts/test.mjs', ...args], { encoding: 'utf8' });
}

test('integration names both excluded methods and propagates failures', t => {
  const result = run(t, ['.NET'], 1);
  assert.equal(result.status, 1);
  for (const name of ['252', claim, rotation, `FullyQualifiedName!=${claim}&FullyQualifiedName!=${rotation}`])
    assert.ok(result.stdout.includes(name), result.stdout);
});

test('manual diagnostics run just the pair and propagate failures', t => {
  const result = run(t, ['--manual'], 1);
  assert.equal(result.status, 1);
  assert.equal(result.stdout.match(/^HOST /gm)?.length, 1);
  assert.ok(result.stdout.includes(`FullyQualifiedName=${claim}|FullyQualifiedName=${rotation}`));
});
