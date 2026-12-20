#!/usr/bin/env node
// Follows a job until it ends: node follow.mjs <job ID>
// Prints each line the agent writes on standard output, and each status, such as "[Running]", on standard error.
// After a dropped connection, or a minute without a word, it connects again with Last-Event-ID, so no line is lost or
// printed twice.
import { authorization, refusal, run, sleep, url, worthRetrying } from './tutti.mjs';

const id = process.argv[2];
if (!id) {
  console.error('Give the job ID: node follow.mjs <job ID>');
  process.exit(2);
}

let lastEventId = ''; // the id of the last event received: where to start again
let printed = 0;      // output lines printed
let seen = 0;         // output lines received since the stream last started from the beginning
let shownStatus = '';

/** Handles one event; true when the job has ended. */
function handle(event) {
  if (event.id) lastEventId = event.id;
  switch (event.name) {
    case 'output':
      if (++seen > printed) {
        console.log(JSON.parse(event.data).line);
        printed = seen;
      }
      return false;
    case 'status': {
      const { status } = JSON.parse(event.data);
      if (status !== shownStatus) console.error(`[${(shownStatus = status)}]`);
      return false;
    }
    case 'reset': // Tutti could not find the place: the stream starts again, so skip the lines already printed
      seen = 0;
      return false;
    case 'end':
      return true;
    default:
      return false;
  }
}

/** Reads the stream once; true when the job has ended, false when the connection was lost first. */
async function readStream() {
  const silence = new AbortController();
  const timer = setTimeout(() => silence.abort(), 60_000); // 3 keep-alives missed: the connection is gone
  try {
    const headers = { Authorization: authorization, Accept: 'text/event-stream' };
    if (lastEventId) headers['Last-Event-ID'] = lastEventId;
    const response = await fetch(`${url}/api/jobs/${id}/events`, { headers, signal: silence.signal });
    if (!response.ok) throw await refusal(response);

    const decoder = new TextDecoder();
    let buffer = '';
    let event = { name: '', data: '', id: '' };
    for await (const chunk of response.body) {
      timer.refresh();
      buffer += decoder.decode(chunk, { stream: true });
      let end;
      while ((end = buffer.indexOf('\n')) >= 0) {
        const line = buffer.slice(0, end).replace(/\r$/, '');
        buffer = buffer.slice(end + 1);
        if (line === '') { // a blank line ends an event
          if (handle(event)) return true;
          event = { name: '', data: '', id: '' };
        } else if (!line.startsWith(':')) { // a line that starts with ':' is a keep-alive
          const colon = line.indexOf(':');
          const field = colon < 0 ? line : line.slice(0, colon);
          const value = colon < 0 ? '' : line.slice(colon + 1).replace(/^ /, '');
          if (field === 'event') event.name = value;
          else if (field === 'data') event.data += (event.data ? '\n' : '') + value;
          else if (field === 'id') event.id = value;
        }
      }
    }
    return false;
  } finally {
    clearTimeout(timer);
  }
}

await run(async () => {
  for (;;) {
    try {
      if (await readStream()) return;
    } catch (error) {
      if (error.name !== 'AbortError' && !worthRetrying(error)) throw error;
    }
    await sleep(2000); // the stream's retry: 2000
  }
});
