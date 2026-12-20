// J03 · Join a factory
import { journey } from '../assets/journey.js';

journey({
  "open": {
    "tag": "Journey 03",
    "title": "Join a|factory",
    "mode": "join"
  },
  "code": {
    "tag": "On a member computer",
    "title": "Copy the|join code",
    "shot": "factory",
    "note": "Anyone with the code can join.",
    "point": [
      0.94,
      0.51
    ]
  },
  "join": {
    "tag": "Welcome · illustrated",
    "title": "Use the existing invitation",
    "cards": [
      [
        "Join with a code",
        "Start on a computer without a factory."
      ],
      [
        "Join code",
        "Paste every group, including the last one."
      ],
      [
        "Join",
        "Tutti checks the code and saves membership."
      ]
    ]
  },
  "checksum": {
    "tag": "Troubleshooting",
    "title": "A typing error|can stop a join",
    "host": "Join code  /  structure",
    "code": "Factory name + secret\n        ↓\nGroups of four\n        +\nFour-character checksum",
    "note": "Only the structure is shown here."
  },
  "wait": {
    "tag": "Rate limit",
    "title": "Five failed attempts",
    "cards": [
      [
        "60 seconds",
        "The node counts recent failures."
      ],
      [
        "Next attempt",
        "Wait for the indicated delay."
      ]
    ]
  },
  "ring": {
    "tag": "Jobs · Computers",
    "title": "Wait for|a peer",
    "shot": "computers",
    "note": "Membership and current presence are separate."
  },
  "close": {
    "tag": "Journey 03 · next step",
    "title": "Check the ring.|Choose who can run jobs.",
    "mode": "end"
  }
});
