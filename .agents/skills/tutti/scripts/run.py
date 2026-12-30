"""Tutti owner API for a single workflow. Requires Python 3.9+ and curl."""
import argparse
import json
import subprocess
import sys
import tempfile
import time
from pathlib import Path
from uuid import UUID

BASE = "https://tutti.local/api"


class Tutti:
    def __init__(self, directory, mode):
        self.mode = mode
        self.local = mode == "local"
        self.external = mode == "external"
        self.jar = directory / "cookies"
        self.headers = directory / "headers"
        self.curl = ["curl", "-q", "-sS", "--max-time", "30", "--noproxy", "*"]
        if self.local:
            self.curl += ["--resolve", "tutti.local:443:127.0.0.1"]
        self.request("/session")
        for line in self.jar.read_text().splitlines():
            fields = line.split("\t")
            if len(fields) == 7 and fields[5] == "__Host-Tutti-CSRF":
                self.headers.write_text("X-CSRF-Token: " + fields[6] + "\n")
                return
        raise ValueError("Tutti did not issue a CSRF cookie")

    def request(self, path, body=None):
        args = self.curl + ["-w", "\n%{http_code}", BASE + path]
        if path == "/session":
            args += ["-c", str(self.jar)]
        else:
            args += ["-b", str(self.jar)]
        if body is not None:
            args += ["-H", "@" + str(self.headers), "-H", "Content-Type: application/json",
                     "--data-binary", "@-"]
        result = subprocess.run(args, input=json.dumps(body), text=True,
                                stdout=subprocess.PIPE, check=True)
        data, code = result.stdout.rsplit("\n", 1)
        if not code.startswith("2"):
            raise ValueError(f"{path} HTTP {code} {data[:500]}")
        return json.loads(data) if data else None

    def check(self, run, run_id):
        definition = run["definition"]
        if (
            run["id"] != run_id
            or bool(definition.get("localOnly", False)) is not self.local
            or bool(definition.get("externalOnly", False)) is not self.external
        ):
            raise ValueError("Run ID or execution mode mismatch")
        return run["status"]


def execute(api, action, run_id, file):
    path = "/workflows/" + run_id
    print(f"https://tutti.local/workflows/{run_id}", flush=True)
    if action == "start":
        definition = json.loads(file.read_text())
        if bool(definition.get("localOnly", False)) is not api.local or bool(definition.get("externalOnly", False)) is not api.external:
            raise ValueError("Set localOnly/externalOnly to match the selected mode")
        run = api.request("/workflows", {"id": run_id, "definition": definition})
    else:
        run = api.request(path)
        api.check(run, run_id)
        if action == "artifacts":
            print(json.dumps(api.request(path + "/artifacts")))
            return 0
        if action == "resume":
            choices = json.loads(file.read_text())
            failed = {s["jobId"] for s in api.request(path + "/resume")["steps"]
                      if s["state"] == "failed"}
            if not isinstance(choices, list) or not choices or any(
                    s["jobId"] not in failed for s in choices):
                raise ValueError("Select current failed jobs only")
            run = api.request(path + "/resume", {"steps": choices})

    deadline = time.monotonic() + 300
    previous = None
    while True:
        status = api.check(run, run_id)
        summary = [status, run["jobs"], run.get("hasPendingWork", False)]
        if summary != previous:
            print(json.dumps(summary), flush=True)
            previous = summary
        if status == "Succeeded" and not summary[2]:
            print(json.dumps(api.request(path + "/artifacts")))
            return 0
        if status not in ("Running", "Queued"):
            if status == "Failed":
                print(json.dumps(api.request(path + "/resume")))
            return 1
        if time.monotonic() >= deadline:
            print("Still active. Continue with watch and the same ID.")
            return 7
        time.sleep(10)
        run = api.request(path)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("mode", choices=["factory", "local", "external"])
    parser.add_argument("action", choices=["start", "watch", "resume", "artifacts"])
    parser.add_argument("id", type=UUID)
    parser.add_argument("file", nargs="?", type=Path)
    args = parser.parse_args()
    if (args.action in ("start", "resume")) != bool(args.file):
        parser.error("Only start and resume require a JSON file")
    with tempfile.TemporaryDirectory() as directory:
        api = Tutti(Path(directory), args.mode)
        return execute(api, args.action, str(args.id), args.file)


if __name__ == "__main__":
    try:
        sys.exit(main())
    except (OSError, ValueError, KeyError, TypeError, subprocess.CalledProcessError) as error:
        sys.exit(f"Tutti error: {error}. Check the run ID before retrying.")
