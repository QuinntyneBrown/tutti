"""Shared by the examples: Tutti's address, token and certificate authority, and one call to Tutti.

Python 3.9 or later, standard library only. It reads three environment variables:
  TUTTI_URL      Tutti's address; https://tutti.local if it is not set
  TUTTI_TOKEN    a client token, from Tutti under Clients & network
  TUTTI_CA_CERT  Tutti's certificate authority, tutti-ca.pem, if this computer does not trust it yet
"""
import json
import os
import ssl
import sys
import time
import urllib.error
import urllib.request

URL = os.environ.get("TUTTI_URL", "https://tutti.local").rstrip("/")
TOKEN = os.environ.get("TUTTI_TOKEN")
if not TOKEN:
    sys.exit("Set TUTTI_TOKEN to a client token: create one in Tutti, under Clients & network.")
CA_CERT = os.environ.get("TUTTI_CA_CERT")

# With cafile, this context trusts only Tutti's authority; without it, the authorities this Python trusts.
CONTEXT = ssl.create_default_context(cafile=CA_CERT)


class TuttiError(Exception):
    """Tutti refused the request; the message is Tutti's own words."""

    def __init__(self, status, problem):
        super().__init__(problem.get("detail") or problem.get("title") or f"Tutti answered {status}")
        self.status = status
        self.problem = problem


def refusal(error):
    """Reads an HTTPError: problem details as JSON, or the gateway's plain text."""
    text = error.read().decode("utf-8", "replace")
    try:
        problem = json.loads(text)
    except ValueError:
        problem = {"title": text.strip()}
    return TuttiError(error.code, problem if isinstance(problem, dict) else {})


def request(path, method="GET", body=None, headers=None):
    """A request to Tutti with the token."""
    data = json.dumps(body).encode() if body is not None else None
    req = urllib.request.Request(URL + path, data=data, method=method, headers={"Authorization": f"Bearer {TOKEN}", **(headers or {})})
    if data is not None:
        req.add_header("Content-Type", "application/json")
    return req


def api(path, method="GET", body=None, headers=None):
    """Calls Tutti and returns its JSON answer. A refusal raises TuttiError; a lost connection raises OSError."""
    try:
        with urllib.request.urlopen(request(path, method, body, headers), context=CONTEXT, timeout=30) as response:
            text = response.read()
            return json.loads(text) if text else None
    except urllib.error.HTTPError as error:
        raise refusal(error) from None


def untrusted(error):
    """True when the certificate check failed."""
    reason = getattr(error, "reason", error)
    return isinstance(reason, ssl.SSLCertVerificationError) or isinstance(error, ssl.SSLCertVerificationError)


def worth_retrying(error):
    """True for an error that sending again may cure: a lost connection, or Tutti asking to wait."""
    if isinstance(error, TuttiError):
        return error.status in (429, 502, 503)
    return isinstance(error, OSError) and not untrusted(error)


def run(main):
    """Runs main, and turns an error into one line on standard error and exit code 1."""
    try:
        main()
    except TuttiError as error:
        sys.exit(f"Tutti refused the request: {error}")
    except OSError as error:
        if untrusted(error):
            sys.exit("Tutti's certificate is not trusted. Set TUTTI_CA_CERT to tutti-ca.pem, Tutti's certificate authority, "
                     "which you can download in Tutti, under Clients & network, then Network.")
        sys.exit(f"Could not reach Tutti at {URL}: {getattr(error, 'reason', error)}")


def sleep(seconds):
    time.sleep(seconds)
