// J04 · Leave a factory or rotate its secret
import { journey } from '../assets/journey.js';

journey({
  "open": {
    "tag": "Journey 04",
    "title": "Leave or|rotate?",
    "mode": "drop"
  },
  "where": {
    "tag": "Settings · Factory",
    "title": "Choose the|scope",
    "shot": "factory",
    "note": "Review running work before changing membership."
  },
  "leave": {
    "tag": "This computer",
    "title": "Leave the factory",
    "shot": "leave",
    "note": "The confirmation gives you a chance to stay."
  },
  "running": {
    "tag": "Work in progress · illustrated",
    "title": "Hand the job back",
    "cards": [
      [
        "Stop",
        "The local agent stops."
      ],
      [
        "Requeue",
        "The attempt count stays the same."
      ],
      [
        "Leave",
        "Peers mark the computer offline."
      ]
    ]
  },
  "rotate": {
    "tag": "All members",
    "title": "Rotate the secret",
    "shot": "leave",
    "note": "Online peers receive the new secret."
  },
  "grace": {
    "tag": "Rotation · illustrated",
    "title": "A short overlap",
    "cards": [
      [
        "Now",
        "Online computers switch keys."
      ],
      [
        "After 60 seconds",
        "The old key is rejected."
      ],
      [
        "On return",
        "Rejoin with the current code."
      ]
    ]
  },
  "close": {
    "tag": "Journey 04 · remember",
    "title": "Pause for a break.|Leave to disconnect.",
    "mode": "end"
  }
});
