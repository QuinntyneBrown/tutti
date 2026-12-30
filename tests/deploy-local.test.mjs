// L2-058 AC11, AC13. No real service, network or user settings.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { copyFileSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

test('Mac deployment recovers from old locks and only records a matching version', { skip: process.platform === 'win32' }, t => {
  const cwd = mkdtempSync(join(tmpdir(), 'deploy test '));
  t.after(() => rmSync(cwd, { recursive: true, force: true }));
  const data = join(cwd, 'Library/Application Support/Tutti');
  mkdirSync(join(data, 'deploy.lock'), { recursive: true });
  mkdirSync(join(cwd, 'scripts'));
  mkdirSync(join(cwd, 'installer/macos'), { recursive: true });
  copyFileSync(new URL('../scripts/deploy-local', import.meta.url), join(cwd, 'scripts/deploy-local'));
  writeFileSync(join(cwd, 'VERSION'), '1.2.3\n');
  writeFileSync(join(cwd, 'installer/macos/install.sh'), `#!/bin/bash
set -e
if { : >&9; } 2>/dev/null; then exit 42; fi
/usr/bin/python3 - "$HOME/Library/Application Support/Tutti/deploy.flock" <<'PYTHON'
import fcntl, sys
with open(sys.argv[1], "a") as lock:
    try:
        fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
    except BlockingIOError:
        pass
    else:
        sys.exit("the parent released its lock before installation finished")
PYTHON
echo "$@" > options
`, { mode: 0o755 });
  const marker = join(data, 'DEPLOYED_COMMIT');
  writeFileSync(marker, 'previous');
  const shims = join(cwd, 'shims');
  writeFileSync(shims, `git() { if [ "$1" = rev-parse ]; then echo selected; fi; }
sleep() { true; }
curl() { printf '{"version":"%s"}' "$HEALTH"; }
`);
  const run = (version, force = true) => spawnSync('/bin/bash', ['scripts/deploy-local', ...(force ? ['--force'] : []), '--no-https'], {
    cwd, env: { ...process.env, HOME: cwd, BASH_ENV: shims, HEALTH: version }, timeout: 15000, encoding: 'utf8'
  });
  const stale = run('1.2.2', false);
  assert.equal(stale.status, 1, stale.stderr);
  assert.equal(readFileSync(marker, 'utf8'), 'previous');
  const fresh = run('1.2.3');
  assert.equal(fresh.status, 0, fresh.stderr);
  assert.equal(readFileSync(join(cwd, 'options'), 'utf8').trim(), '--no-https --force');
  assert.equal(readFileSync(marker, 'utf8').trim(), 'selected');
});
