// J02 · Create a factory
import { journey } from '../assets/journey.js';

journey({
  "open": {
    "tag": "Journey 02",
    "title": "Create a|factory",
    "mode": "single"
  },
  "welcome": {
    "tag": "Welcome · illustrated",
    "title": "Start on one computer",
    "cards": [
      [
        "Welcome",
        "Open https://tutti.local"
      ],
      [
        "Create a factory",
        "Enter a factory name."
      ],
      [
        "Create factory",
        "The Jobs page opens."
      ]
    ]
  },
  "name": {
    "tag": "Factory name · example",
    "title": "Choose a name|that will last",
    "host": "Welcome  /  Factory name",
    "code": "Studio\n\n1–64 characters",
    "note": "Everyone who joins sees this name."
  },
  "identity": {
    "tag": "Behind the name",
    "title": "Two factories named Studio",
    "cards": [
      [
        "Studio A",
        "The first computer creates its own secret."
      ],
      [
        "Studio B",
        "A different secret gives this group a different identity."
      ]
    ]
  },
  "check": {
    "tag": "Jobs · Computers",
    "title": "Look for|your computer",
    "shot": "computers",
    "note": "The first member can run jobs alone."
  },
  "invite": {
    "tag": "Settings · Factory",
    "title": "Invite a|trusted peer",
    "shot": "factory",
    "note": "The join code stays hidden in this recording.",
    "point": [
      0.945,
      0.5
    ]
  },
  "close": {
    "tag": "Journey 02 · next step",
    "title": "One factory,|one invitation to share",
    "mode": "end"
  }
});
