# 03 · Join a factory

One join code turns another computer into part of the factory. Here's how joining works.

On the welcome page, choose Join, paste the join code from any computer already in the factory, and press Join.

The code is the factory's name and secret in Crockford base thirty two, in groups of four, ending in a four character checksum.

Change one character and the checksum fails. The code is refused, and the computer doesn't join.

After five failed attempts in a minute, the next one is told to wait, with a Retry After header.

Once joined, every datagram is sealed with AES two fifty six GCM, under a key derived from the secret. Other factories can't read it.

If nobody in the factory is online yet, the ring reads No peers found yet, until a peer answers.

That's journey three. Within five seconds, the new computer shows up online on every peer.
