// J15 · Stay in sync through network drops
import { journey } from '../assets/journey.js';

journey({
  "open": {
    "tag": "Journey 15",
    "title": "Stay in sync|through a drop",
    "mode": "drop"
  },
  "presence": {
    "tag": "Computers · live installation",
    "title": "Check who|is online",
    "shot": "computers"
  },
  "split": {
    "tag": "Network split · illustrated",
    "title": "Work continues on each side",
    "cards": [
      [
        "Desktop",
        "Knows the laptop’s events through number 41."
      ],
      [
        "Laptop",
        "Finishes a job and records event 42."
      ]
    ]
  },
  "wake": {
    "tag": "Reconnect · illustrated",
    "title": "The laptop|returns",
    "mode": "join"
  },
  "sync": {
    "tag": "Reconciliation · example",
    "title": "Fill the gap",
    "host": "Events from the laptop",
    "code": "Desktop has    1 … 41\nLaptop has     1 … 42\n\nRequest        42\nDesktop has    1 … 42"
  },
  "claims": {
    "tag": "Duplicate work · illustrated",
    "title": "Resolve competing claims",
    "cards": [
      [
        "Compare",
        "Earlier hybrid timestamp wins."
      ],
      [
        "Tie",
        "Lower node ID wins."
      ],
      [
        "Stop",
        "The losing run is superseded."
      ]
    ]
  },
  "close": {
    "tag": "Journey 15 · remember",
    "title": "Check presence.|Trace the job.",
    "mode": "end"
  }
});
