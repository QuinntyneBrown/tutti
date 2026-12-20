#!/usr/bin/env python3
"""Checks the token: python3 whoami.py

Prints "Signed in as <client name>".
"""
from tutti import api, run


def main():
    client = api("/api/client")
    print(f"Signed in as {client['name']}")


run(main)
