# Observe and command a node

## Overview

An operator uses a ground station to monitor a Tutti worker and send requests. Each UDP datagram holds one space packet. Its application process identifier (APID) selects the stream. The node process owns the socket.

## Description

### Define bidirectional CCSDS packets over UDP

Set Tutti:Telemetry:Listen and Destination to numeric IP:port endpoints of the same family. Both default to absent. Set PathMtu (default 1500 bytes) to the smallest link MTU. The payload limit reserves 48 bytes for IPv6 and UDP. Use a protected network because UDP exposes telemetry in clear text.

The [CCSDS primary header](https://ccsds.org/Pubs/133x0b2e2.pdf) uses three big-endian words. Word one holds version 0, type 0 for telemetry or 1 for commands, secondary header present and an 11-bit APID (1–20 state, 21 failures, 22 responses, 100 commands). Word two holds flags 11 and a wrapping 14-bit sequence per APID. Word three counts bytes after byte 5 minus one. Byte 6 selects schema 1. Bytes 7–14 hold signed Unix milliseconds UTC and bytes 15–30 hold the RFC 4122 node UUID in network order (command target or telemetry source). Byte 31 begins a UTF-8 JSON object. Invalid envelopes have no effect. A disabled listener accepts nothing.

### Publish every state message at 20 Hz

CyclicPublisher runs only with a destination. A monotonic deadline advances by 50 ms per tick and skips elapsed intervals. Each cycle reads one immutable snapshot from each source. Source loops refresh independently. The envelope carries cycle, capturedMs, sampledMs, ageMs, stale and data. Missing samples carry null times and stale=true. APIDs 1–12 cover Identity, Lifecycle, Process, CPU, Memory, Runtime, Disk, Interfaces, Membership, Peers, Transport and Publisher. APIDs 13–20 cover Queue, Job, Workflow, Agent, Progress, Timing, Result and Command. Publisher reports local drops including socket errors. UDP cannot confirm remote receipt.

## Requirements

| L2 ID | Refines (L1) | Requirement |
|---|---|---|
| L2-237 | L1-030 | The node shall exchange bounded CCSDS packets over configurable UDP endpoints. |
| L2-238 | L1-030 | The publisher shall send twenty state groups every 50 ms independently of job execution. |

## Diagrams

The operator targets a particular node.

![Context](diagrams/context.png)

The ground station and node exchange datagrams on a trusted network.

![Containers](diagrams/container.png)

The transport checks the envelope before passing a command to a handler.

![Components](diagrams/component.png)

The packet codec separates wire validation from socket lifetime.

![Types](diagrams/classes.png)

Receivers can identify and decode packets from every node.

![Define bidirectional CCSDS packets over UDP](diagrams/237.png)

Operators receive a coherent snapshot every 50 ms from each running node.

![Publish every state message at 20 Hz](diagrams/238.png)
