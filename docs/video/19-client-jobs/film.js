// J19 · Run jobs from a client program
import { journey } from '../assets/journey.js';

journey({
  "open": {
    "tag": "Journey 19",
    "title": "Run a job|from a client",
    "mode": "single"
  },
  "draft": {
    "tag": "Authenticated request · example",
    "title": "Define the|task",
    "host": "POST /api/jobs",
    "code": "{\n  \"kind\": \"custom\", \"title\": \"Count\",\n  \"prompt\": \"Count invoices as a JSON integer.\",\n  \"timeLimitSeconds\": 600,\n  \"output\": { \"format\": \"json\",\n    \"schema\": { \"type\": \"integer\" } }\n}"
  },
  "key": {
    "tag": "Submission · example",
    "title": "Keep the job identifier",
    "host": "Request and response",
    "code": "Idempotency-Key: invoices-2026-12\nContent-Type: application/json\n\n202 Accepted\nLocation: /api/jobs/{id}"
  },
  "wait": {
    "tag": "Job details · illustrated",
    "title": "Check who sent it and why it waits",
    "cards": [
      [
        "client.name",
        "The program that submitted this job."
      ],
      [
        "idempotencyKey",
        "The key sent with the draft."
      ],
      [
        "waiting.message",
        "Why no computer can take the job yet."
      ]
    ]
  },
  "schema": {
    "tag": "Job details · existing job",
    "title": "Check the output contract",
    "shot": "schema"
  },
  "read": {
    "tag": "Example · three invoices",
    "title": "Read the|answer",
    "host": "GET /api/jobs/{id} · excerpt",
    "code": "{\n  \"status\": \"Succeeded\",\n  \"result\": { \"output\": 3 }\n}\n\nGET /api/jobs/{id}/output"
  },
  "stop": {
    "tag": "Cancellation · example",
    "title": "Confirm the|outcome",
    "host": "Authenticated requests",
    "code": "POST /api/jobs/{id}/cancel\n\nGET  /api/jobs/{id}\n\n\"status\": \"Cancelled\""
  },
  "close": {
    "tag": "Journey 19 · remember",
    "title": "One request.|One result.",
    "mode": "end"
  }
});
