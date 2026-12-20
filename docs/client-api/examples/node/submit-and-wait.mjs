#!/usr/bin/env node
// Sends a job and waits for it to end:
//   node submit-and-wait.mjs [--schema total.schema.json] [--callback <url>] "<prompt>"
// Prints "Sent job <job ID>" and each status on standard error, then the output on standard output: text as it is,
// JSON indented. Exits 0 when the job succeeds and 1 when it fails or is cancelled. With --callback, Tutti also posts
// to that address when the job ends, signed with the secret in TUTTI_CALLBACK_SECRET (see callback-server.mjs).
import { randomUUID } from 'node:crypto';
import { readFile } from 'node:fs/promises';
import { parseArgs } from 'node:util';
import { api, run, sleep, worthRetrying } from './tutti.mjs';

const { values, positionals } = parseArgs({
  allowPositionals: true,
  options: { schema: { type: 'string' }, callback: { type: 'string' } },
});
const prompt = positionals.join(' ');
if (!prompt) {
  console.error('Give the prompt: node submit-and-wait.mjs [--schema <file>] [--callback <url>] "<prompt>"');
  process.exit(2);
}

/** Tries again after a lost connection or a busy Tutti: 1, 2, 4 and 8 s apart, or as Retry-After says. */
async function retrying(call) {
  for (let attempt = 1; ; attempt++) {
    try {
      return await call();
    } catch (error) {
      if (attempt === 5 || !worthRetrying(error)) throw error;
      await sleep(1000 * 2 ** (attempt - 1));
    }
  }
}

await run(async () => {
  const draft = { kind: 'custom', title: prompt.split('\n')[0].slice(0, 200), prompt, timeLimitSeconds: 600 };
  if (values.schema) draft.output = { format: 'json', schema: JSON.parse(await readFile(values.schema, 'utf8')) };
  if (values.callback) {
    const secret = process.env.TUTTI_CALLBACK_SECRET;
    if (!secret) throw new Error('Set TUTTI_CALLBACK_SECRET to a secret of 16 to 256 characters for the callback.');
    draft.callback = { url: values.callback, secret };
  }

  // One key for every try: if an answer is lost, sending again gives back the same job instead of a second one.
  const key = randomUUID();
  const { jobId } = await retrying(() => api('/api/jobs', { method: 'POST', body: draft, headers: { 'Idempotency-Key': key } }));
  console.error(`Sent job ${jobId}`);

  let shown = '';
  for (;;) {
    const job = await retrying(() => api(`/api/jobs/${jobId}`));
    const status = job.status === 'Running' && job.nodeName ? `Running on ${job.nodeName}`
      : job.waiting ? `Queued: ${job.waiting.message}` : job.status;
    if (status !== shown) console.error((shown = status));

    if (job.status === 'Succeeded' || job.status === 'Failed') {
      const output = job.result?.output;
      if (typeof output === 'string') process.stdout.write(output.endsWith('\n') ? output : `${output}\n`);
      else if (output !== undefined && output !== null) console.log(JSON.stringify(output, null, 2));
      if (job.status === 'Failed') {
        console.error(`The job failed: ${job.result?.summary}`);
        process.exitCode = 1;
      }
      return;
    }
    if (job.status === 'Cancelled') {
      process.exitCode = 1;
      return;
    }
    await sleep(1000);
  }
});
