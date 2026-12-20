#!/usr/bin/env python3
"""Receives Tutti's callbacks and checks each signature: TUTTI_CALLBACK_SECRET=... python3 callback_server.py [port]

Listens on port 8787, or the port given, on every address, so Tutti on another computer of the home network can reach
it. Prints "<type> <job ID> <status>", such as "job.succeeded ... Succeeded", for each callback and answers 204; for a
body or signature that does not check out, prints "bad signature" and answers 401.
"""
import hashlib
import hmac
import json
import os
import sys
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

SECRET = os.environ.get("TUTTI_CALLBACK_SECRET")
if not SECRET:
    sys.exit("Set TUTTI_CALLBACK_SECRET to the callback secret you send with your jobs.")
PORT = int(sys.argv[1]) if len(sys.argv) > 1 else 8787


def verify(secret, header, body, now=None):
    """True when the Tutti-Signature header, t=<unix seconds>,v1=<hex>, is the HMAC-SHA256 of "<t>.<body>" under the
    secret, and t is within 5 minutes of now. body is the raw bytes, exactly as they arrived."""
    parts = dict(part.strip().split("=", 1) for part in (header or "").split(",") if "=" in part)
    try:
        t = int(parts["t"])
    except (KeyError, ValueError):
        return False
    if abs((now or time.time()) - t) > 300:
        return False
    expected = hmac.new(secret.encode(), parts["t"].encode() + b"." + body, hashlib.sha256).hexdigest()
    return hmac.compare_digest(expected, parts.get("v1", ""))


handled = set()  # Tutti-Delivery values: a retry of a callback already handled is answered, not handled again


class CallbackHandler(BaseHTTPRequestHandler):
    def do_POST(self):
        length = int(self.headers.get("Content-Length", 0))
        if length > 1024 * 1024:  # far more than any callback
            self.send_response(413)
            self.end_headers()
            return
        body = self.rfile.read(length)
        if not verify(SECRET, self.headers.get("Tutti-Signature"), body):
            print("bad signature", flush=True)
            self.send_response(401)
            self.end_headers()
            return
        delivery = self.headers.get("Tutti-Delivery")
        if delivery not in handled:
            handled.add(delivery)
            event = json.loads(body)
            print(f"{event['type']} {event['jobId']} {event['status']}", flush=True)
            # Do the work here, or queue it: Tutti waits 10 s for the answer, then tries again.
        self.send_response(204)
        self.end_headers()

    def log_message(self, format, *args):  # noqa: A002 - the base class names it so
        pass  # one line per callback is printed above


server = ThreadingHTTPServer(("", PORT), CallbackHandler)
print(f"Listening on port {server.server_address[1]}", flush=True)
server.serve_forever()
