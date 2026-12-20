// The certificate for the Mac's network name (L2-075). The gateway keeps one server certificate that names
// tutti.local, <name>.local (the Bonjour local host name) and the Mac's home network address. It checks the name
// and the address every NETWORK_CHECK_MS, and issues a new certificate from Tutti's local CA (installer/macos/
// local-ca.sh) when either changed, when none is there, or when it expires within RENEW_BEFORE_DAYS.

import { execFileSync } from 'node:child_process';
import { X509Certificate } from 'node:crypto';
import { existsSync, readFileSync } from 'node:fs';
import os from 'node:os';
import path from 'node:path';

export const NETWORK_PORT = 7443;
/** How often the name and address are checked: a change is served within a minute. */
export const NETWORK_CHECK_MS = 15_000;
export const RENEW_BEFORE_DAYS = 30;
const DAY = 24 * 60 * 60 * 1000;

/** True for a home network IPv4 address: 10/8, 172.16/12 or 192.168/16 (RFC 1918). */
export function isPrivateIPv4(address) {
  const [a, b] = String(address).split('.').map(Number);
  return a === 10 || (a === 172 && b >= 16 && b <= 31) || (a === 192 && b === 168);
}

/** The Mac's home network IPv4 address: Wi-Fi or Ethernet (en*) first, then any other interface; null without one. */
export function pickAddress(interfaces) {
  const names = Object.keys(interfaces).sort((a, b) => Number(!/^en\d/.test(a)) - Number(!/^en\d/.test(b)) || a.localeCompare(b, 'en', { numeric: true }));
  for (const name of names) {
    for (const entry of interfaces[name] ?? []) {
      const v4 = entry.family === 'IPv4' || entry.family === 4;
      if (v4 && !entry.internal && isPrivateIPv4(entry.address)) return entry.address;
    }
  }
  return null;
}

/**
 * The Mac's network name, as `scutil --get LocalHostName` gives it, in lower case (answered as <name>.local), and
 * its home network address.
 */
export function readNetwork({ path: searchPath = process.env.PATH, interfaces = os.networkInterfaces } = {}) {
  let name = '';
  try {
    name = execFileSync('scutil', ['--get', 'LocalHostName'], { encoding: 'utf8', env: { ...process.env, PATH: searchPath } }).trim().toLowerCase();
  } catch {
    // Not a Mac, or no local host name set: no network name to serve.
  }
  return { name, address: pickAddress(interfaces()) };
}

/** True when the certificate names every host and the address, and does not expire within RENEW_BEFORE_DAYS. */
export function certificateCovers(pem, { hostnames, address }, now = Date.now()) {
  let cert;
  try {
    cert = new X509Certificate(pem);
  } catch {
    return false;
  }
  if (Date.parse(cert.validTo) - now < RENEW_BEFORE_DAYS * DAY) return false;
  const names = new Set((cert.subjectAltName ?? '').split(', '));
  return hostnames.every((h) => names.has(`DNS:${h}`)) && (!address || names.has(`IP Address:${address}`));
}

/**
 * Issues network.pem and network-key.pem in tlsDir from the local CA, naming publicHostname, <name>.local, address
 * and extraHostnames (L2-002 AC5: issues.<hostname>).
 */
export function issueNetworkCert({ caScript, tlsDir, publicHostname, name, address, extraHostnames = [] }) {
  execFileSync('bash', ['-c', 'source "$0"; issue_network_cert "$@"', caScript, tlsDir, publicHostname, name, address ?? '', ...extraHostnames],
    { stdio: ['ignore', 'ignore', 'pipe'] });
}

/**
 * Keeps the network certificate current. `check()` reads the name and address and, when the certificate does not
 * cover them or is about to expire, issues a new one and calls `onChange` with it. `current` is what is served:
 * { cert, key, name, address }.
 */
export function createCertificateKeeper({ tlsDir, caScript, publicHostname, extraHostnames = [], read = readNetwork, issue = issueNetworkCert, now = Date.now, onChange = () => {}, log = console }) {
  const extra = extraHostnames.filter(Boolean);
  const certFile = path.join(tlsDir, 'network.pem');
  const keyFile = path.join(tlsDir, 'network-key.pem');
  const keeper = {
    current: null,
    /** Returns true when a new certificate was issued. */
    check() {
      const { name, address } = read();
      const hostnames = [publicHostname, name && `${name}.local`, ...extra].filter(Boolean);
      const have = existsSync(certFile) && existsSync(keyFile) ? readFileSync(certFile) : null;
      let issued = false;
      if (name && !(have && certificateCovers(have, { hostnames, address }, now()))) {
        issue({ caScript, tlsDir, publicHostname, name, address, extraHostnames: extra });
        issued = true;
        log.log?.(`gateway: issued a certificate for ${hostnames.join(', ')}${address ? `, ${address}` : ''}`);
      }
      const changed = issued || !keeper.current || keeper.current.name !== name || keeper.current.address !== address;
      if (changed && existsSync(certFile)) {
        keeper.current = { cert: readFileSync(certFile), key: readFileSync(keyFile), name, address };
        onChange(keeper.current);
      }
      return issued;
    },
  };
  return keeper;
}
