// J18 · Connect a client program
import { journey } from '../assets/journey.js';

journey({
  "open": {
    "tag": "Journey 18",
    "title": "Connect a|client program",
    "mode": "join"
  },
  "new": {
    "tag": "Clients & network · Clients",
    "title": "Start on the receiving computer",
    "shot": "clients"
  },
  "name": {
    "tag": "New client · unsaved example",
    "title": "Name the|program",
    "shot": "client"
  },
  "copy": {
    "tag": "After creation · illustrated",
    "title": "Keep the token private",
    "cards": [
      [
        "Store once",
        "Save the value before closing the dialog."
      ],
      [
        "Load at runtime",
        "Use TUTTI_TOKEN. Keep the value out of source files and shell history."
      ]
    ]
  },
  "check": {
    "tag": "Trusted local certificate · example",
    "title": "Check the|identity",
    "host": "Bash · from the repository root",
    "code": "cd docs/client-api/examples/curl\nsource ./tutti.sh\napi \"$TUTTI_URL/api/client\""
  },
  "manage": {
    "tag": "Clients · illustrated",
    "title": "Manage one program at a time",
    "cards": [
      [
        "Rename",
        "Update the display name in Clients."
      ],
      [
        "Revoke",
        "Further requests return HTTP 401."
      ],
      [
        "Jobs",
        "Previously submitted jobs continue after revocation."
      ]
    ]
  },
  "close": {
    "tag": "Journey 18 · remember",
    "title": "One program.|One token.",
    "mode": "end"
  }
});
