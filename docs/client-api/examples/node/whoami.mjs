#!/usr/bin/env node
// Checks the token: node whoami.mjs
// Prints "Signed in as <client name>". It uses node:https, so it can trust Tutti's authority in the request's TLS
// options: set TUTTI_CA_CERT to tutti-ca.pem. Without it, Node trusts what it always does, plus NODE_EXTRA_CA_CERTS.
import https from 'node:https';
import { readFileSync } from 'node:fs';
import { authorization, refusal, run, url } from './tutti.mjs';

// With ca, this request trusts only Tutti's authority.
const ca = process.env.TUTTI_CA_CERT ? readFileSync(process.env.TUTTI_CA_CERT) : undefined;

function get(path) {
  return new Promise((resolve, reject) => {
    const request = https.get(url + path, { headers: { Authorization: authorization }, ca, timeout: 30_000 }, (response) => {
      const chunks = [];
      response.on('data', (chunk) => chunks.push(chunk));
      response.on('end', async () => {
        const text = Buffer.concat(chunks).toString('utf8');
        if (response.statusCode !== 200) reject(await refusal(new Response(text, { status: response.statusCode })));
        else resolve(JSON.parse(text));
      });
    });
    request.on('timeout', () => request.destroy(new Error('No answer in 30 s')));
    request.on('error', reject);
  });
}

await run(async () => {
  const client = await get('/api/client');
  console.log(`Signed in as ${client.name}`);
});
