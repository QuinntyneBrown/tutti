#!/usr/bin/env python3
"""Sends a job and waits for it to end:

  python3 submit_and_wait.py [--schema total.schema.json] [--callback <url>] "<prompt>"

Prints "Sent job <job ID>" and each status on standard error, then the output on standard output: text as it is, JSON
indented. Exits 0 when the job succeeds and 1 when it fails or is cancelled. With --callback, Tutti also posts to that
address when the job ends, signed with the secret in TUTTI_CALLBACK_SECRET (see callback_server.py).
"""
import argparse
import json
import os
import sys
import uuid

from tutti import api, run, sleep, worth_retrying

parser = argparse.ArgumentParser(description="Send a job to Tutti and wait for it.")
parser.add_argument("--schema", help="a JSON Schema file: the output is JSON that must match it")
parser.add_argument("--callback", help="an address on this computer or the home network to call when the job ends")
parser.add_argument("prompt", nargs="+", help="what the agent should do")
args = parser.parse_args()
prompt = " ".join(args.prompt)


def retrying(call):
    """Tries again after a lost connection or a busy Tutti: 1, 2, 4 and 8 s apart."""
    for attempt in range(1, 6):
        try:
            return call()
        except Exception as error:  # noqa: BLE001 - worth_retrying decides
            if attempt == 5 or not worth_retrying(error):
                raise
            sleep(2 ** (attempt - 1))


def main():
    draft = {"kind": "custom", "title": prompt.splitlines()[0][:200], "prompt": prompt, "timeLimitSeconds": 600}
    if args.schema:
        with open(args.schema, encoding="utf-8") as file:
            draft["output"] = {"format": "json", "schema": json.load(file)}
    if args.callback:
        secret = os.environ.get("TUTTI_CALLBACK_SECRET")
        if not secret:
            sys.exit("Set TUTTI_CALLBACK_SECRET to a secret of 16 to 256 characters for the callback.")
        draft["callback"] = {"url": args.callback, "secret": secret}

    # One key for every try: if an answer is lost, sending again gives back the same job instead of a second one.
    key = str(uuid.uuid4())
    job_id = retrying(lambda: api("/api/jobs", "POST", draft, {"Idempotency-Key": key}))["jobId"]
    print(f"Sent job {job_id}", file=sys.stderr, flush=True)

    shown = ""
    while True:
        job = retrying(lambda: api(f"/api/jobs/{job_id}"))
        status = job["status"]
        if status == "Running" and job.get("nodeName"):
            line = f"Running on {job['nodeName']}"
        elif job.get("waiting"):
            line = f"Queued: {job['waiting']['message']}"
        else:
            line = status
        if line != shown:
            print(line, file=sys.stderr, flush=True)
            shown = line

        if status in ("Succeeded", "Failed"):
            output = (job.get("result") or {}).get("output")
            if isinstance(output, str):
                print(output, end="" if output.endswith("\n") else "\n")
            elif output is not None:
                print(json.dumps(output, indent=2))
            if status == "Failed":
                sys.exit(f"The job failed: {job['result'].get('summary')}")
            return
        if status == "Cancelled":
            sys.exit(1)
        sleep(1)


run(main)
