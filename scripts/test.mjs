#!/usr/bin/env node
// Default to the bounded pre-push checks. --full runs all automated suites.
import { spawnSync } from 'node:child_process';
import { existsSync } from 'node:fs';
import path from 'node:path';
import { stripVTControlCharacters } from 'node:util';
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

const integration = [
  { name: 'tooling (node --test)', cmd: process.execPath, args: ['--test', 'tests/*.test.mjs'], cwd: root },
  { name: '.NET (dotnet test)', cmd: 'dotnet', args: ['test', manual ? 'tests/Tutti.Acceptance' : 'Tutti.slnx', '--nologo', '--verbosity', 'quiet', '--filter', filter], cwd: path.join(root, 'backend') },
  { name: 'Angular (ng test)', cmd: npm, args: ['test'], cwd: web, needs: path.join(web, 'node_modules') },
  // L2-055, L2-056: the app in Chromium at each breakpoint, and axe, keyboard and reduced-motion checks
  // (Playwright fetches Chromium on first run).
  { name: 'Browser (Playwright)', cmd: npm, args: ['run', 'e2e'], cwd: web, needs: path.join(web, 'node_modules', '@playwright', 'test') },
];

// L2-253. Keep the selection deterministic on all hosts.
const tooling = ['test-runner', 'traceability', 'bundle-budget', 'web-origins'];
const acceptance = ['SubmitJobTests', 'JobStateTests', 'CommandSlotTests', 'Telemetry', 'NodeCommandTests',
  'NodeSettingsTests', 'ClientJobsTests', 'QueryJobsTests', 'RetryJobTests', 'CancelJobTests',
  'JobDetailContractTests', 'JobBoardContractTests', 'JobWorkspaceTests'];
const browsers = ['workflows.spec.ts', 'artifacts.spec.ts', 'agent-priority.spec.ts'];
const dotnet = (project, ...options) => ({
  summary: /^Passed!.*Passed:\s*(\d+),/m,
  name: '.NET ' + project, cmd: 'dotnet', cwd: path.join(root, 'backend'),
  args: ['test', 'tests/' + project, '--nologo', '--verbosity', 'quiet', ...options],
});
const [node, , angular, browser] = integration;
const push = [
  { ...node, summary: /^.* pass (\d+)\s*$/m, args: ['--test', ...tooling.map(name => 'tests/' + name + '.test.mjs')] },
  dotnet('Tutti.Node.Tests'),
  dotnet('Tutti.Acceptance', '--filter', acceptance.map(name => 'FullyQualifiedName~Tutti.Acceptance.' + name).join('|')),
  { ...angular, summary: /^\s*Tests\s+(\d+) passed/m, args: ['run', 'test:push'] },
  { ...browser, summary: /^\s*(\d+) passed/m, args: ['run', 'e2e', '--', ...browsers] },
];

const args = process.argv.slice(2);
const only = manual ? ['.NET'] : args.filter(arg => arg !== '--full');
const suites = args.length ? integration : push;
const matches = (suite, arg) => suite.name.toLowerCase().includes(arg.toLowerCase());
if (only.some(arg => !arg || !suites.some(suite => matches(suite, arg)))) {
  console.error('Unknown suite. Use tooling, .NET, Angular or Browser.');
  process.exit(1);
}
const baseline = 1856;
const target = Math.round(baseline / 5);
let passed = 0;
if (suites === push) console.log(`Pre-push target: ${target} of ${baseline} baseline cases`);

let failed = 0;
for (const suite of suites) {
  if (only.length && !only.some(arg => matches(suite, arg))) continue;
  console.log(`\n=== ${suite.name} ===`);
  if (suite.cmd === 'dotnet' && !manual && !suite.name.endsWith('Node.Tests')) {
    for (const name of diagnostics) console.log('Skipped (issue 252, npm run test:manual): ' + name);
  }
  if (suite.needs && !existsSync(suite.needs)) {
    console.error(`Missing ${path.relative(root, suite.needs)}: run "npm ci" in ${path.relative(root, suite.cwd)} first.`);
    failed++;
    continue;
  }
  const res = spawnSync(suite.cmd, suite.args, {
    cwd: suite.cwd, shell: process.platform === 'win32' && suite.cmd === npm,
    stdio: suites === push ? ['inherit', 'pipe', 'inherit'] : 'inherit',
    encoding: 'utf8', maxBuffer: 16 * 1024 * 1024,
    env: { ...process.env, DOTNET_CLI_UI_LANGUAGE: 'en-US' },
  });
  if (res.stdout) {
    process.stdout.write(res.stdout);
    passed += Number(suite.summary.exec(stripVTControlCharacters(res.stdout))?.[1] ?? 0);
  }
  if (res.status !== 0) {
    console.error(`--- ${suite.name} failed (exit ${res.status ?? res.error?.code})`);
    failed++;
  }
}
if (suites === push) {
  console.log(`Passed ${passed} of ${baseline} baseline cases`);
  if (!failed && passed !== target) {
    console.error(`Expected ${target} passing cases. Review the suite totals and selection.`);
    failed++;
  }
}
console.log(failed ? `\n${failed} suite(s) failed` : '\nAll suites passed');
process.exit(failed ? 1 : 0);
