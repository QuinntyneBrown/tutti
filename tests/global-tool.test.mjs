// Traces to: L2-321 AC1-3
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync, spawnSync } from 'node:child_process';
import { mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const root = fileURLToPath(new URL('../', import.meta.url));
test('the installed .NET tool inspects the watcher outside the checkout without a token', t => {
  const cwd = mkdtempSync(path.join(tmpdir(), 'tool home '));
  t.after(() => rmSync(cwd, { recursive: true, force: true }));
  const version = readFileSync(path.join(root, 'VERSION'), 'utf8').trim();
  const tools = path.join(cwd, '.dotnet/tools');
  const env = { ...process.env, DOTNET_CLI_HOME: cwd, DOTNET_NOLOGO: '1', TUTTI_TOKEN: '',
    PATH: [tools, cwd, process.env.PATH].join(path.delimiter) };
  if (process.platform === 'win32') {
    for (const key of Object.keys(env)) if (key.toLowerCase() === 'path' && key !== 'PATH') delete env[key];
  }
  const dotnet = (...args) => execFileSync('dotnet', args, { cwd, env, encoding: 'utf8' });
  dotnet('pack', path.join(root, 'backend/src/Tutti.Cli'), '-o', cwd);
  dotnet('tool', 'update', '--global', 'QuinntyneBrown.Tutti.Cli', '--version', version, '--source', cwd);
  assert.match(dotnet('tool', 'list', '--global'), /quinntynebrown\.tutti\.cli\s+\S+\s+tutti/i);
  assert.equal(execFileSync('tutti', ['--version'], { cwd, env, encoding: 'utf8' }).trim(), version);
  if (process.platform === 'darwin') {
    const status = (output, exit = 0) => {
      writeFileSync(path.join(cwd, 'launchctl'), `#!/bin/sh
test "$1" = print || exit 99
echo '${output}'
exit ${exit}
`, { mode: 0o755 });
      return spawnSync('tutti', ['update-status'], { cwd, env, encoding: 'utf8' });
    };
    const idle = status('state = not running\nruns = 5\nlast exit code = 0\nrun interval = 60 seconds');
    assert.equal(idle.status, 0, idle.stderr);
    assert.match(idle.stdout, /healthy/i);
    assert.match(idle.stdout, /60 seconds/);
    assert.equal(status('state = running').status, 0);
    assert.equal(status('state = not running\nruns = 0').status, 1);
    assert.equal(status('state = not running\nlast exit code = 1').status, 1);
    assert.equal(status('', 113).status, 1);
    // Windows task states, including Ready with no future trigger, use the same report parser.
    const ready = 'state = Ready\nlast exit code = 0';
    assert.equal(status(ready).status, 1);
    assert.equal(status(ready + '\nnext check = 2030-01-02T10:00:00').status, 0);
    assert.equal(status('state = Disabled\nlast exit code = 0').status, 1);
    assert.equal(status('state = Running').status, 0);
  }
  dotnet('tool', 'uninstall', '--global', 'QuinntyneBrown.Tutti.Cli');
});
