#!/usr/bin/env python3
"""Follows a job until it ends: python3 follow.py <job ID>

Prints each line the agent writes on standard output, and each status, such as "[Running]", on standard error. After a
dropped connection, or a minute without a word, it connects again with Last-Event-ID, so no line is lost or printed
twice.
"""
import http.client
import json
import sys
import urllib.error
import urllib.request

from tutti import CONTEXT, refusal, request, run, sleep, worth_retrying

if len(sys.argv) != 2:
    sys.exit("Give the job ID: python3 follow.py <job ID>")
job_id = sys.argv[1]

last_event_id = ""  # the id of the last event received: where to start again
printed = 0         # output lines printed
seen = 0            # output lines received since the stream last started from the beginning
shown_status = ""


def handle(name, data, event_id):
    """Handles one event; True when the job has ended."""
    global last_event_id, printed, seen, shown_status
    if event_id:
        last_event_id = event_id
    if name == "output":
        seen += 1
        if seen > printed:
            print(json.loads(data)["line"], flush=True)
            printed = seen
    elif name == "status":
        status = json.loads(data)["status"]
        if status != shown_status:
            print(f"[{status}]", file=sys.stderr, flush=True)
            shown_status = status
    elif name == "reset":  # Tutti could not find the place: the stream starts again, so skip the lines already printed
        seen = 0
    return name == "end"


def read_stream():
    """Reads the stream once; True when the job has ended, False when the connection was lost first."""
    headers = {"Accept": "text/event-stream"}
    if last_event_id:
        headers["Last-Event-ID"] = last_event_id
    # timeout=60: a read that waits a minute, 3 keep-alives missed, means the connection is gone.
    with urllib.request.urlopen(request(f"/api/jobs/{job_id}/events", headers=headers), context=CONTEXT, timeout=60) as response:
        name, data, event_id = "", [], ""
        for raw in response:
            line = raw.decode("utf-8").rstrip("\r\n")
            if line == "":  # a blank line ends an event
                if handle(name, "\n".join(data), event_id):
                    return True
                name, data, event_id = "", [], ""
            elif not line.startswith(":"):  # a line that starts with ':' is a keep-alive
                field, _, value = line.partition(":")
                value = value[1:] if value.startswith(" ") else value
                if field == "event":
                    name = value
                elif field == "data":
                    data.append(value)
                elif field == "id":
                    event_id = value
    return False


def main():
    while True:
        try:
            if read_stream():
                return
        except urllib.error.HTTPError as error:
            failure = refusal(error)
            if not worth_retrying(failure):
                raise failure from None
        except (OSError, http.client.HTTPException) as error:
            if isinstance(error, OSError) and not worth_retrying(error):
                raise
        sleep(2)  # the stream's retry: 2000


run(main)
