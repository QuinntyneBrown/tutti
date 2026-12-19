import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { mkdtemp, readFile, rm, stat, writeFile, mkdir, cp } from 'node:fs/promises';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { makeSite } from './helpers.mjs';

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const exists = (p) => stat(p).then(() => true, () => false);

async function fakeRepo() {
  const root = await makeSite({
    'tools/issues-viewer/index.html': '<!DOCTYPE html>v1',
    'docs/issues/001-a.md': '# 001 — A',
    'docs/issues/002-b.md': '# 002 — B',
    'docs/specs/L2.md': '# L2',
    'docs/design-system/tokens/tokens.css': ':root{}',
    'docs/detailed-designs/x/y/README.md': '# Y',
    'docs/journeys.md': '# Journeys',
    'docs/hosting-macos.md': '# Hosting',
    'docs/other.md': 'not published',
  });
  await mkdir(path.join(root, 'scripts'), { recursive: true });
  await cp(path.join(repoRoot, 'scripts/sync-issues.sh'), path.join(root, 'scripts/sync-issues.sh'));
  return root;
}

function sync(root, target, extraEnv = {}) {
  return execFileSync('bash', [path.join(root, 'scripts/sync-issues.sh'), '--quiet'], {
    env: { ...process.env, TUTTI_ISSUES_SITE_DIR: target, ...extraEnv },
    encoding: 'utf8',
  });
}

describe('scripts/sync-issues.sh', () => {
  for (const variant of ['rsync', 'copy fallback']) {
    // L2-003 AC1, AC2
    test(`publishes the issues site and mirrors deletions (${variant})`, async (t) => {
      const root = await fakeRepo();
      const target = path.join(await mkdtemp(path.join(os.tmpdir(), 'tutti-site-')), 'issues-site');
      let env = {};
      if (variant === 'copy fallback') {
        if (process.platform === 'win32') { t.skip('needs a POSIX PATH built from symlinks (macOS and Linux only)'); return; }
        // Hide rsync by running with a PATH that only holds the basic tools.
        const bin = await mkdtemp(path.join(os.tmpdir(), 'tutti-bin-'));
        for (const tool of ['bash', 'cp', 'mv', 'rm', 'mkdir', 'mktemp', 'date', 'chmod', 'dirname', 'basename', 'cat', 'sed']) {
          const real = execFileSync('bash', ['-c', `command -v ${tool}`], { encoding: 'utf8', env: { PATH: '/usr/bin:/bin' } }).trim();
          execFileSync('ln', ['-s', real, path.join(bin, tool)]);
        }
        env = { PATH: bin };
      } else {
        try { execFileSync('bash', ['-c', 'command -v rsync']); } catch { t.skip('rsync not installed'); return; }
      }

      assert.equal(sync(root, target, env), '');
      for (const rel of [
        'tools/issues-viewer/index.html',
        'docs/issues/001-a.md',
        'docs/issues/002-b.md',
        'docs/specs/L2.md',
        'docs/design-system/tokens/tokens.css',
        'docs/detailed-designs/x/y/README.md',
        'docs/journeys.md',
        'docs/hosting-macos.md',
      ]) {
        assert.ok(await exists(path.join(target, rel)), rel);
      }
      assert.equal(await exists(path.join(target, 'docs/other.md')), false);
      const stamp = (await readFile(path.join(target, '.deployed-at'), 'utf8')).trim();
      assert.match(stamp, /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}Z$/);

      await rm(path.join(root, 'docs/issues/002-b.md'));
      await writeFile(path.join(root, 'tools/issues-viewer/index.html'), '<!DOCTYPE html>v2');
      sync(root, target, env);
      assert.equal(await exists(path.join(target, 'docs/issues/002-b.md')), false);
      assert.equal(await readFile(path.join(target, 'tools/issues-viewer/index.html'), 'utf8'), '<!DOCTYPE html>v2');
      assert.equal(await exists(path.join(target, 'docs/issues/001-a.md')), true);
    });
  }

  test('fails clearly when the viewer is missing', async () => {
    const root = await fakeRepo();
    await rm(path.join(root, 'tools'), { recursive: true });
    assert.throws(() => sync(root, path.join(root, 'out')), /index\.html not found/);
  });
});
