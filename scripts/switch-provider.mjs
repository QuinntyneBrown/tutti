#!/usr/bin/env node
// Run on the Tutti host: node scripts/switch-provider.mjs [provider]
import { isDeepStrictEqual as equal } from 'node:util';

async function switchProvider(provider = 'codex') {
  const port = process.env.TUTTI_NODE_PORT ?? '7700';
  if (!/^\d{1,5}$/.test(port) || +port < 1 || +port > 65535) throw Error('Invalid TUTTI_NODE_PORT');
  const origin = 'http://127.0.0.1:' + port;
  const headers = { origin, 'content-type': 'application/json' };

  async function request(path, method = 'GET', body) {
    const response = await fetch(origin + '/api/' + path, {
      method, headers, body: JSON.stringify(body), redirect: 'error', signal: AbortSignal.timeout(90000),
    });
    if (!response.ok) {
      const problem = await response.json().catch(() => ({}));
      const detail = Object.values(problem.errors ?? {}).flat().join(' ') || problem.title;
      throw Error(method + ' ' + path + ' failed (' + response.status + '): ' + (detail || response.statusText));
    }
    return response;
  }

  const session = await request('session');
  const cookies = session.headers.getSetCookie().map(c => c.split(';')[0]);
  const csrf = cookies.find(c => c.startsWith('__Host-Tutti-CSRF='));
  if (!csrf || !cookies.some(c => c.startsWith('__Host-Tutti='))) throw Error('Missing local Tutti session');
  headers.cookie = cookies.join('; ');
  headers['x-csrf-token'] = csrf.slice(csrf.indexOf('=') + 1);

  const profiles = await (await request('node/agents/probe', 'POST')).json();
  const readSettings = async () => (await request('node/settings')).json();
  const current = await readSettings();
  if (!current.agentPriority.includes(provider)) throw Error('Choose a configured provider: ' + current.agentPriority.join(', '));
  const profile = profiles.find(p => p.name === provider);
  if (!profile?.installed) throw Error(provider + ' unavailable: ' + (profile?.reason ?? 'probe failed'));

  // Priority controls routing. A label exposes the preference independently of live availability.
  const prefix = 'default-provider-';
  const label = prefix + provider;
  const agentPriority = [provider, ...current.agentPriority.filter(name => name !== provider)];
  const labels = [...current.labels.filter(l => !l.startsWith(prefix)), label];
  if (!equal(current.agentPriority, agentPriority) || !equal(current.labels, labels)) {
    await request('node/settings', 'PUT', { agentPriority, labels });
  }

  const saved = await readSettings();
  const node = await (await request('node')).json();
  const advertised = node.capabilities.filter(c => c.startsWith('label:' + prefix));
  if (!equal(saved.agentPriority, agentPriority) || !equal(saved.labels, labels) ||
      !node.capabilities.includes('agent:' + provider) || !equal(advertised, ['label:' + label])) {
    throw Error('Verification failed. Check local priority and advertised capabilities before retrying.');
  }
  console.log(node.name + ' priority: ' + agentPriority.join(', '));
  console.log('Advertised: agent:' + provider + ', label:' + label);
}

try {
  if (process.argv.length > 3) throw Error('Usage: node scripts/switch-provider.mjs [provider]');
  await switchProvider(process.argv[2]);
} catch (error) {
  console.error('Provider switch failed:', error.cause?.message ?? error.message);
  process.exitCode = 1;
}
