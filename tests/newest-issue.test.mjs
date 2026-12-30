// L2-001 AC8 — newest eligible issue on the fetched branch
import test from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync, spawnSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';

test('selects the highest compatible open slice from origin/main only', t => {
  const cwd = mkdtempSync(join(tmpdir(), 'tutti-select-'));
  t.after(() => rmSync(cwd, { recursive: true, force: true }));
  const git = (...args) => execFileSync('git', args, { cwd });
  const script = fileURLToPath(new URL('../scripts/newest-issue.mjs', import.meta.url));
  const select = () => execFileSync(process.execPath, [script], { cwd, encoding: 'utf8' }).trim();
  const issue = (number, meta) => writeFileSync(join(cwd, 'docs/issues', number + '-task.md'), '# Task\n\n' + meta);
  const publish = () => {
    git('add', 'docs');
    git('-c', 'user.name=Test', '-c', 'user.email=test@example.org', '-c', 'commit.gpgSign=false', 'commit', '-qm', 'fixture');
    git('update-ref', 'refs/remotes/origin/main', 'HEAD');
  };
  git('init', '-q');
  mkdirSync(join(cwd, 'docs/issues'), { recursive: true });
  assert.notEqual(spawnSync(process.execPath, [script], { cwd }).status, 0);
  const open = '**Status:** Open · **Type:** Slice';
  issue(401, open + ' · **OS:** ' + (process.platform === 'win32' ? 'darwin' : 'win32'));
  issue(402, '**Status:** Open · **Type:** Epic');
  issue(403, '**Status:** Completed · **Type:** Slice\n' + open);
  issue(404, '**Status:** Open');
  issue('TEMPLATE', open);
  publish();
  assert.equal(select(), '');
  issue(339, open);
  issue(307, open);
  publish();
  issue(401, open);
  issue(500, open);
  assert.equal(select(), 'docs/issues/339-task.md');
  issue(1000, open + ' · **OS:** ' + process.platform);
  issue(999, open);
  publish();
  assert.equal(select(), 'docs/issues/1000-task.md');
});
