// J23 · Build a client from the docs
import { journey } from '../assets/journey.js';

journey({
  "open": {
    "tag": "Journey 23",
    "title": "Build a client|from the docs",
    "mode": "all"
  },
  "map": {
    "tag": "Repository · docs/client-api",
    "title": "Find the|right file",
    "host": "docs/client-api/",
    "code": "README.md      Routes and responses\nopenapi.yaml   Request and response schemas\nexamples/\n  curl/        Shell scripts\n  node/        JavaScript\n  python/      Standard library\n  web/         Browser client"
  },
  "token": {
    "tag": "Clients · unsaved example",
    "title": "Configure|the sample",
    "shot": "client",
    "note": "Set TUTTI_TOKEN and TUTTI_URL."
  },
  "trust": {
    "tag": "Network · Certificate",
    "title": "Set TUTTI_CA_CERT if needed",
    "shot": "certificate"
  },
  "curl": {
    "tag": "Shell · from repository root",
    "title": "Check the|identity",
    "host": "Terminal",
    "code": "cd docs/client-api/examples\n./curl/whoami.sh\n\n# Example response\nSigned in as Build script"
  },
  "submit": {
    "tag": "From examples · choose one",
    "title": "Send a test|prompt",
    "host": "Terminal",
    "code": "node node/submit-and-wait.mjs \"List two primes.\"\n\n# Or use Python\npython3 python/submit_and_wait.py \"List two primes.\""
  },
  "next": {
    "tag": "Examples · choose a pattern",
    "title": "Reuse the part you need",
    "cards": [
      [
        "Live output",
        "node/follow.mjs resumes a dropped stream."
      ],
      [
        "Delivery",
        "python/callback_server.py checks signatures."
      ],
      [
        "Web client",
        "web/app.js connects with a token and follows events."
      ]
    ]
  },
  "close": {
    "tag": "Journey 23 · remember",
    "title": "Start small.|Keep the checks.",
    "mode": "end"
  }
});
