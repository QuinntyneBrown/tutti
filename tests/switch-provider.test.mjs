// L2-028 AC17 — exercise the command against a loopback node.
import test from 'node:test';
import assert from 'node:assert/strict';
import { createServer } from 'node:http';
import { execFile } from 'node:child_process';
import { promisify } from 'node:util';

test('switch, verify, repeat and refuse unavailable providers', async t => {
  let settings = { agentPriority: ['claude', 'agy', 'codex'], labels: ['gpu', 'default-provider-claude'] };
  let writes = 0, advertise = true, probes = 0;
  const server = createServer(async (req, res) => {
    const send = value => res.end(JSON.stringify(value));
    if (req.url === '/api/session') {
      res.setHeader('Set-Cookie', ['__Host-Tutti=id; HttpOnly', '__Host-Tutti-CSRF=token; Secure']);
      return res.end();
    }
    if (req.method !== 'GET' && (req.headers['x-csrf-token'] !== 'token' || !req.headers.cookie?.includes('__Host-Tutti=id'))) {
      res.writeHead(403).end();
      return;
    }
    if (req.url === '/api/node/agents/probe' && req.method === 'POST') {
      probes++;
      return send([{ name: 'codex', installed: true }, { name: 'claude', installed: false, reason: 'usage-limit' },
        { name: 'agy', installed: true }]);
    }
    if (req.url === '/api/node/settings') {
      if (req.method === 'PUT') {
        writes++;
        let data = '';
        for await (const chunk of req) data += chunk;
        settings = JSON.parse(data);
      }
      return send({ ...settings, slots: 3 });
    }
    if (req.url === '/api/node') return send({ name: 'test', capabilities: [
      'agent:codex', 'agent:agy', ...advertise ? settings.labels.map(l => 'label:' + l) : []] });
    res.writeHead(404).end();
  });
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
  t.after(() => server.close());
  const run = (...args) => promisify(execFile)(process.execPath, ['scripts/switch-provider.mjs', ...args],
    { env: { ...process.env, TUTTI_NODE_PORT: String(server.address().port) } });
  await run();
  assert.deepEqual(settings, { agentPriority: ['codex', 'claude', 'agy'], labels: ['gpu', 'default-provider-codex'] });
  await run('codex');
  assert.equal(probes, 2);
  await assert.rejects(run('claude'), /usage-limit/);
  await assert.rejects(run('missing'), /configured/);
  assert.equal(writes, 1);
  await run('agy');
  assert.deepEqual(settings, { agentPriority: ['agy', 'codex', 'claude'], labels: ['gpu', 'default-provider-agy'] });
  advertise = false;
  await assert.rejects(run('codex'), /verification failed/i);
});
