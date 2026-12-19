import { test } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { readFile } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const render = (fn, ...args) =>
  execFileSync('bash', ['-c', `source "$0"; ${fn} "$@"`, path.join(repoRoot, 'scripts/lib/host-launchd.sh'), ...args], { encoding: 'utf8' });

// L2-003 AC3
test('render_issues_sync_plist watches the issue sources with a 1 second throttle', () => {
  const plist = render('render_issues_sync_plist', '/Users/me/tutti', '/Users/me/.local/share/tutti-host');
  assert.match(plist, /<string>com\.tutti\.issues-sync<\/string>/);
  const watch = /<key>WatchPaths<\/key>\s*<array>([\s\S]*?)<\/array>/.exec(plist)[1];
  assert.deepEqual([...watch.matchAll(/<string>([^<]+)<\/string>/g)].map((m) => m[1]), [
    '/Users/me/tutti/docs/issues',
    '/Users/me/tutti/docs/journeys.md',
    '/Users/me/tutti/tools/issues-viewer',
  ]);
  assert.match(plist, /<key>ThrottleInterval<\/key>\s*<integer>1<\/integer>/);
  assert.match(plist, /<string>\/Users\/me\/tutti\/scripts\/sync-issues\.sh<\/string>/);
  assert.match(plist, /<string>\/Users\/me\/\.local\/share\/tutti-host\/data\/issues-site<\/string>/);
});

test('render_gateway_plist configures the issues virtual host', () => {
  const plist = render('render_gateway_plist', '/r', '/h', 'tutti.qb', '/usr/local/bin/node');
  assert.match(plist, /<key>TUTTI_ISSUES_HOSTNAME<\/key>\s*<string>issues\.tutti\.qb<\/string>/);
  assert.match(plist, /<key>TUTTI_ISSUES_ROOT<\/key>\s*<string>\/h\/data\/issues-site<\/string>/);
});

test('plist values are XML-escaped', () => {
  const plist = render('render_issues_sync_plist', '/tmp/a&b<c>', '/h');
  assert.match(plist, /\/tmp\/a&amp;b&lt;c&gt;\/docs\/issues/);
});

// L2-003 AC4
test('Git hooks run the sync script and never fail the Git command', async () => {
  for (const hook of ['post-commit', 'post-merge']) {
    const file = path.join(repoRoot, '.githooks', hook);
    const body = await readFile(file, 'utf8');
    assert.match(body, /scripts\/sync-issues\.sh" --quiet/);
    assert.match(body, /exit 0\s*$/);
    // Git's index is the source of truth: Windows file systems have no executable bit.
    const mode = execFileSync('git', ['ls-files', '-s', `.githooks/${hook}`], { cwd: repoRoot, encoding: 'utf8' }).split(' ')[0];
    assert.equal(mode, '100755', `${hook} is committed as executable`);
  }
});
