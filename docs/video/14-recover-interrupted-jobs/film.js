// J14 · Recover interrupted jobs
import { journey } from '../assets/journey.js';

journey({
  "open": {
    "tag": "Journey 14",
    "title": "Recover an|interrupted job",
    "mode": "drop"
  },
  "budget": {
    "tag": "New job · Attempts",
    "title": "Set a limit before submitting",
    "shot": "attempts",
    "point": [
      0.18,
      0.65
    ]
  },
  "lease": {
    "tag": "Illustrated outage",
    "title": "The last heartbeat starts the clock",
    "cards": [
      [
        "0 seconds",
        "Last heartbeat from the laptop."
      ],
      [
        "5 seconds",
        "The next heartbeat is missing."
      ],
      [
        "Over 20 seconds",
        "The lease has expired."
      ]
    ]
  },
  "handoff": {
    "tag": "Example · attempt 1 of 3",
    "title": "Follow the|same job",
    "host": "Event sequence",
    "code": "JobClaimed    laptop\nJobHeartbeat  laptop\n\nJobRequeued   lease-expired\nJobClaimed    desktop"
  },
  "restart": {
    "tag": "Restart · illustrated",
    "title": "What if the laptop returns first?",
    "cards": [
      [
        "Attempts left",
        "Requeue with the reason interrupted."
      ],
      [
        "Limit reached",
        "Fail with the summary “Interrupted by node restart”."
      ]
    ]
  },
  "facts": {
    "tag": "Job details · private fields hidden",
    "title": "Check the|attempt",
    "shot": "attempt",
    "point": [
      0.43,
      0.45
    ]
  },
  "close": {
    "tag": "Journey 14 · remember",
    "title": "Count the runs.|Check the result.",
    "mode": "end"
  }
});
