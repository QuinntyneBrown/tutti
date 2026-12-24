#!/usr/bin/env node
// Runs the latency, heartbeat and idle benchmarks (L2-050, L2-283, L2-051) and prints their results, which are also written to
// backend/bench-results/*.json. They take several minutes. Settings, all optional:
//   TUTTI_BENCH_NODES (32), TUTTI_BENCH_JOBS (1000), TUTTI_BENCH_IDLE_SECONDS (300)
// Pass a filter to run one: npm run bench -- Idle
import { spawnSync } from 'node:child_process';
import { readdirSync, readFileSync, rmSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const backend = path.join(path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..'), 'backend');
const results = path.join(backend, 'bench-results');
rmSync(results, { recursive: true, force: true });
// Each class in its own process: the idle benchmark measures the process's memory, which the others would leave inflated.
const filter = process.argv[2];
const classes = ['LatencyBenchmarks', 'HeartbeatBenchmarks', 'IdleBenchmarks'];
let failed = 0;
for (const name of classes) {
  const args = ['test', 'tests/Tutti.Benchmarks', '--nologo', '--logger', 'console;verbosity=normal',
    '--filter', filter ? `FullyQualifiedName~${name}&FullyQualifiedName~${filter}` : `FullyQualifiedName~${name}`];
  const run = spawnSync('dotnet', args, {
    cwd: backend, stdio: 'inherit', env: { ...process.env, TUTTI_BENCH: '1', TUTTI_BENCH_RESULTS: results },
  });
  if (run.status !== 0) failed++;
}
try {
  for (const file of readdirSync(results)) console.log(`\n${file}\n${readFileSync(path.join(results, file), 'utf8')}`);
} catch { console.log('\nNo results were written.'); }
process.exit(failed ? 1 : 0);
