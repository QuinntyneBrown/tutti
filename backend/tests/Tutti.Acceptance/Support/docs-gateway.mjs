// The gateway in front of a test node, for the client API docs tests (L2-084 to L2-088): the same gateway that
// serves https://tutti.local, with a certificate from a test authority instead of Tutti's own.
// Usage: node docs-gateway.mjs <node address> <certificate.pem> <key.pem>
// Prints {"type":"ready","url":"https://localhost:<port>"} once it listens, and stops when standard input closes.
import https from 'node:https';
import { readFileSync } from 'node:fs';
import { createGateway } from '../../../../scripts/lib/gateway.mjs';

const [apiUrl, certFile, keyFile] = process.argv.slice(2);
if (!apiUrl || !certFile || !keyFile) {
  console.error('Usage: node docs-gateway.mjs <node address> <certificate.pem> <key.pem>');
  process.exit(2);
}

let gateway;
const server = https.createServer({ cert: readFileSync(certFile), key: readFileSync(keyFile) }, (req, res) =>
  gateway.handleRequest(req, res),
);
server.listen(0, '127.0.0.1', () => {
  const { port } = server.address();
  gateway = createGateway({ apiUrl, publicHostname: 'localhost', upstreamHost: new URL(apiUrl).host, httpsPort: port });
  console.log(JSON.stringify({ type: 'ready', url: `https://localhost:${port}` }));
});
process.stdin.resume();
process.stdin.on('end', () => process.exit(0));
