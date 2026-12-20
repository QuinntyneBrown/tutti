// Home network access (L2-076): which devices may connect to the gateway's network listener.
//
// This computer always may. While the owner has turned home network access on, so may devices on the home
// network: IPv4 addresses in the subnet of the interface that holds the Mac's home network address (which is
// private, RFC 1918), and IPv6 link-local or unique-local addresses on that link. Nothing else ever may: the
// internet, another network, a VPN. The switch lives in the node's data folder, which the node writes when the
// owner turns it on or off; the gateway reads it for every connection, so a change applies to the next one.

import { readFileSync } from 'node:fs';
import net from 'node:net';
import { isPrivateIPv4 } from './network-cert.mjs';

/** The file name of the switch, in the node's data folder. */
export const HOME_NETWORK_FILE = 'home-network.json';

/** A socket's remote address in lower case, an IPv4-mapped IPv6 address as plain IPv4. */
export function normalizePeer(address) {
  return String(address ?? '').trim().toLowerCase().replace(/^::ffff:(?=\d+\.\d+\.\d+\.\d+$)/, '');
}

const isLoopback = (host) => host === '::1' || /^127\./.test(host);

const v4 = (address) => String(address).split('.').reduce((n, part) => (n << 8) + Number(part), 0) >>> 0;

/** An IPv6 address as its eight 16-bit groups. */
function v6(address) {
  const [head, tail] = address.split('::');
  const groups = (s) => (s ? s.split(':') : []);
  const h = groups(head);
  const t = tail === undefined ? [] : groups(tail);
  const all = tail === undefined ? h : [...h, ...Array(8 - h.length - t.length).fill('0'), ...t];
  return all.map((g) => parseInt(g, 16));
}

function samePrefix(a, b, bits) {
  const x = v6(a);
  const y = v6(b);
  for (let i = 0; i < 8 && bits > 0; i++, bits -= 16) {
    const mask = bits >= 16 ? 0xffff : (0xffff << (16 - bits)) & 0xffff;
    if ((x[i] & mask) !== (y[i] & mask)) return false;
  }
  return true;
}

const prefixOf = (entry) => Number(String(entry.cidr ?? '').split('/')[1] ?? 64);
const isV4Entry = (e) => e.family === 'IPv4' || e.family === 4;
const isV6Entry = (e) => e.family === 'IPv6' || e.family === 6;

/**
 * True when a connection from `peer` may reach port 7443: from this computer always, from the home network only
 * while `homeNetwork` is on, from anywhere else never. `address` is the Mac's home network address, or null.
 */
export function acceptsPeer(peer, { homeNetwork, interfaces, address }) {
  const [host, zone] = normalizePeer(peer).split('%');
  if (!net.isIP(host)) return false;
  if (isLoopback(host)) return true;
  const entries = Object.entries(interfaces ?? {}).flatMap(([name, list]) => (list ?? []).map((entry) => ({ ...entry, name })));
  if (entries.some((e) => String(e.address).toLowerCase().split('%')[0] === host)) return true;
  if (!homeNetwork || !address) return false;

  const home = entries.find((e) => isV4Entry(e) && e.address === address);
  if (!home) return false;
  if (net.isIPv4(host)) {
    const mask = v4(home.netmask);
    return isPrivateIPv4(host) && (v4(host) & mask) >>> 0 === (v4(address) & mask) >>> 0;
  }
  if (zone && zone !== home.name) return false;
  if (samePrefix(host, 'fe80::', 10)) return true;
  return (
    samePrefix(host, 'fc00::', 7) &&
    entries.some((e) => e.name === home.name && isV6Entry(e) && samePrefix(String(e.address), 'fc00::', 7) && samePrefix(host, String(e.address), prefixOf(e)))
  );
}

/** Whether the owner has turned home network access on: false until the node has written the file saying so. */
export function readHomeNetwork(file) {
  if (!file) return false;
  try {
    return JSON.parse(readFileSync(file, 'utf8')).homeNetwork === true;
  } catch {
    return false;
  }
}
