// J22 · Run jobs with the tutti command
import { journey } from '../assets/journey.js';

journey({
  "open": {
    "tag": "Journey 22",
    "title": "Run jobs from|the terminal",
    "mode": "single"
  },
  "auth": {
    "tag": "Clients · unsaved example",
    "title": "Prepare the|credential",
    "shot": "client",
    "note": "Use TUTTI_TOKEN."
  },
  "setup": {
    "tag": "Terminal · configuration",
    "title": "Check the|destination",
    "host": "Shell",
    "code": "tutti --help\n\n# Example for a second computer\nexport TUTTI_URL=https://studio.local:7443\nexport TUTTI_CA_CERT=~/Downloads/tutti-ca.pem"
  },
  "submit": {
    "tag": "Terminal · example",
    "title": "Save the|job ID",
    "host": "Shell",
    "code": "id=$(tutti submit \"List three prime numbers.\")\n\ntutti jobs --status active\necho \"$id\""
  },
  "follow": {
    "tag": "Job output · text hidden",
    "title": "tutti follow \"$id\"",
    "shot": "output"
  },
  "wait": {
    "tag": "Terminal · example",
    "title": "Save only|the answer",
    "host": "Shell",
    "code": "tutti wait \"$id\" --timeout 10m > answer.txt\n\n# After success\ncat answer.txt"
  },
  "cancel": {
    "tag": "Terminal · alternative",
    "title": "Stop the|job itself",
    "host": "Shell",
    "code": "tutti cancel \"$id\" --wait\n\ntutti jobs --status cancelled"
  },
  "close": {
    "tag": "Journey 22 · remember",
    "title": "One ID.|Three choices.",
    "mode": "end"
  }
});
