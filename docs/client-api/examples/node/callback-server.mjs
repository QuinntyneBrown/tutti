#!/usr/bin/env node
// Receives Tutti's callbacks and checks each signature: TUTTI_CALLBACK_SECRET=… node callback-server.mjs [port]
// Listens on port 8787, or the port given, on every address, so Tutti on another computer of the home network can
// reach it. Logs "<type> <job ID> <status>", such as "job.succeeded … Succeeded", for each callback and answers 204;
// for a body or signature that does not check out, logs "bad signature" and answers 401.
import http from 'node:http';
import { createHmac, timingSafeEqual } from 'node:crypto';

const secret = process.env.TUTTI_CALLBACK_SECRET;
if (!secret) {
  console.error('Set TUTTI_CALLBACK_SECRET to the callback secret you send with your jobs.');
  process.exit(2);
}
const port = Number(process.argv[2] ?? 8787);

/**
 * True when the Tutti-Signature header, t=<unix seconds>,v1=<hex>, is the HMAC-SHA256 of "<t>.<body>" under the
 * secret, and t is within 5 minutes of now. body is the raw bytes, exactly as they arrived.
 */
export function verify(header, body, now = Date.now()) {
  const parts = Object.fromEntries(String(header ?? '').split(',').map((part) => {
    const at = part.indexOf('=');
    return [part.slice(0, at).trim(), part.slice(at + 1).trim()];
  }));
  const t = Number(parts.t);
  if (!Number.isInteger(t) || Math.abs(now / 1000 - t) > 300) return false;
  const expected = createHmac('sha256', secret).update(`${parts.t}.`).update(body).digest();
  const given = Buffer.from(parts.v1 ?? '', 'hex');
  return given.length === expected.length && timingSafeEqual(given, expected);
}

const handled = new Set(); // Tutti-Delivery values: a retry of a callback already handled is answered, not handled again

const server = http.createServer((request, response) => {
  if (request.method !== 'POST') return response.writeHead(405).end();
  const chunks = [];
  let size = 0;
  request.on('data', (chunk) => {
    size += chunk.length;
    if (size > 1024 * 1024) request.destroy(); // far more than any callback
    else chunks.push(chunk);
  });
  request.on('end', () => {
    const body = Buffer.concat(chunks);
    if (!verify(request.headers['tutti-signature'], body)) {
      console.log('bad signature');
      return response.writeHead(401).end();
    }
    const delivery = request.headers['tutti-delivery'];
    if (!handled.has(delivery)) {
      handled.add(delivery);
      const event = JSON.parse(body);
      console.log(`${event.type} ${event.jobId} ${event.status}`);
      // Do the work here, or queue it: Tutti waits 10 s for the answer, then tries again.
    }
    response.writeHead(204).end();
  });
});
server.listen(port, () => console.log(`Listening on port ${server.address().port}`));
