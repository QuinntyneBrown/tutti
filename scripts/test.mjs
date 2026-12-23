#!/usr/bin/env node
// Runs every test suite in the repository and fails if any of them fails:
// the Node tests for the tooling, the .NET unit and acceptance tests in
// backend/, the Angular unit tests in frontend/ and its Playwright browser tests. `npm test` calls this before every push.
import { spawnSync } from 'node:child_process';
import { existsSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const web = path.join(root, 'frontend');
const npm = process.platform === 'win32' ? 'npm.cmd' : 'npm';

const manual = process.argv.includes('--manual');
const diagnostics = [
  'Tutti.Acceptance.ClaimStaggerTests.A_new_job_draws_one_claim_intent_when_eight_nodes_are_free',
  'Tutti.Acceptance.RotateSecretTests.A_rotation_reaches_every_online_member_and_later_traffic_uses_the_new_key',
];
const filter = diagnostics.map(name => 'FullyQualifiedName' + (manual ? '=' : '!=') + name).join(manual ? '|' : '&');

const suites = [
  { name: 'tooling (node --test)', cmd: process.execPath, args: ['--test', 'tests/*.test.mjs'], cwd: root },
  { name: '.NET (dotnet test)', cmd: 'dotnet', args: ['test', manual ? 'tests/Tutti.Acceptance' : 'Tutti.slnx', '--nologo', '--verbosity', 'quiet', '--filter', filter], cwd: path.join(root, 'backend') },
  { name: 'Angular (ng test)', cmd: npm, args: ['test'], cwd: web, needs: path.join(web, 'node_modules') },
  // L2-055, L2-056: the app in Chromium at each breakpoint, and axe, keyboard and reduced-motion checks
  // (Playwright fetches Chromium on first run).
  { name: 'Browser (Playwright)', cmd: npm, args: ['run', 'e2e'], cwd: web, needs: path.join(web, 'node_modules', '@playwright', 'test') },
];

const only = manual ? ['.NET'] : process.argv.slice(2);
let failed = 0;
for (const suite of suites) {
  if (only.length && !only.some((o) => suite.name.toLowerCase().includes(o.toLowerCase()))) continue;
  console.log(`\n=== ${suite.name} ===`);
  if (suite.cmd === 'dotnet' && !manual) {
    for (const name of diagnostics) console.log('Skipped (issue 252, npm run test:manual): ' + name);
  }
  if (suite.needs && !existsSync(suite.needs)) {
    console.error(`Missing ${path.relative(root, suite.needs)}: run "npm ci" in ${path.relative(root, suite.cwd)} first.`);
    failed++;
    continue;
  }
  const res = spawnSync(suite.cmd, suite.args, { cwd: suite.cwd, stdio: 'inherit', shell: process.platform === 'win32' && suite.cmd === npm });
  if (res.status !== 0) {
    console.error(`--- ${suite.name} failed (exit ${res.status ?? res.error?.code})`);
    failed++;
  }
}
console.log(failed ? `\n${failed} suite(s) failed` : '\nAll suites passed');
process.exit(failed ? 1 : 0);
