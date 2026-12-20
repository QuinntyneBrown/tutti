// Shared by the examples: Tutti's address and token, and one call to Tutti with fetch. Node.js 20 or later, no
// dependencies. It reads two environment variables:
//   TUTTI_URL    Tutti's address; https://tutti.local if it is not set
//   TUTTI_TOKEN  a client token, from Tutti under Clients & network
// If this computer does not trust Tutti's certificate authority yet, start Node with NODE_EXTRA_CA_CERTS=tutti-ca.pem.

export const url = (process.env.TUTTI_URL || 'https://tutti.local').replace(/\/+$/, '');
const token = process.env.TUTTI_TOKEN;
if (!token) {
  console.error('Set TUTTI_TOKEN to a client token: create one in Tutti, under Clients & network.');
  process.exit(2);
}
export const authorization = `Bearer ${token}`;

/** Tutti refused the request; the message is Tutti's own words. */
export class TuttiError extends Error {
  constructor(status, problem) {
    super(problem?.detail || problem?.title || `Tutti answered ${status}`);
    this.status = status;
    this.problem = problem;
  }
}

/** Reads a refusal: problem details as JSON, or the gateway's plain text. */
export async function refusal(response) {
  const text = await response.text();
  try {
    return new TuttiError(response.status, JSON.parse(text));
  } catch {
    return new TuttiError(response.status, { title: text.trim() || undefined });
  }
}

/** Calls Tutti and returns its JSON answer. A refusal throws TuttiError; a lost connection throws TypeError. */
export async function api(path, { method = 'GET', body, headers = {} } = {}) {
  const response = await fetch(url + path, {
    method,
    headers: { Authorization: authorization, ...(body ? { 'Content-Type': 'application/json' } : {}), ...headers },
    body: body ? JSON.stringify(body) : undefined,
    signal: AbortSignal.timeout(30_000),
  });
  if (!response.ok) throw await refusal(response);
  return response.status === 204 ? null : response.json();
}

const certificateErrors = new Set([
  'UNABLE_TO_VERIFY_LEAF_SIGNATURE', 'UNABLE_TO_GET_ISSUER_CERT_LOCALLY', 'SELF_SIGNED_CERT_IN_CHAIN', 'DEPTH_ZERO_SELF_SIGNED_CERT',
  'CERT_UNTRUSTED', 'ERR_TLS_CERT_ALTNAME_INVALID',
]);

/** True for an error that sending again may cure: a lost connection, or Tutti asking to wait. */
export function worthRetrying(error) {
  if (error instanceof TuttiError) return [429, 502, 503].includes(error.status);
  return !certificateErrors.has(error?.cause?.code ?? error?.code);
}

export const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));

/** Runs main, and turns an error into one line on standard error and exit code 1. */
export async function run(main) {
  try {
    await main();
  } catch (error) {
    const code = error?.cause?.code ?? error?.code;
    if (certificateErrors.has(code)) {
      console.error(`Tutti's certificate is not trusted. Start Node with NODE_EXTRA_CA_CERTS=tutti-ca.pem, using Tutti's certificate authority, which you can download in Tutti, under Clients & network, then Network.`);
    } else if (error instanceof TuttiError) {
      console.error(`Tutti refused the request: ${error.message}`);
    } else {
      console.error(`Could not reach Tutti at ${url}: ${error?.cause?.message ?? error.message}`);
    }
    process.exitCode = 1;
  }
}
