// J20 · Follow a client's job live
import { journey } from '../assets/journey.js';

journey({
  "open": {
    "tag": "Journey 20",
    "title": "Follow a|client job",
    "mode": "all"
  },
  "stream": {
    "tag": "Event stream · example",
    "title": "Open the|stream",
    "host": "HTTP request · placeholders",
    "code": "GET /api/jobs/{id}/events\nAccept: text/event-stream\nAuthorization: Bearer <token>\n\n# Browser EventSource only\n?access_token=<token>"
  },
  "lines": {
    "tag": "Job details · private lines hidden",
    "title": "Separate progress from results",
    "shot": "output"
  },
  "resume": {
    "tag": "Resume · example",
    "title": "Continue after|a disconnect",
    "host": "Request header and events",
    "code": "Last-Event-ID: <last processed id>\n\nstatus    Job state and final result\noutput    One line of progress\nreset     Rebuild the view"
  },
  "notify": {
    "tag": "Job details · existing job",
    "title": "Find the callback section",
    "shot": "callback"
  },
  "verify": {
    "tag": "Receiver · illustrated",
    "title": "Verify the delivery",
    "cards": [
      [
        "Tutti-Signature",
        "Check HMAC-SHA256 against v1 in constant time."
      ],
      [
        "Timestamp",
        "Reject a difference over five minutes."
      ],
      [
        "Tutti-Delivery",
        "Handle each delivery ID once."
      ]
    ]
  },
  "retry": {
    "tag": "Delivery · retry schedule",
    "title": "Watch the|attempts",
    "host": "After a failed delivery",
    "code": "Retry delays   30 s, 1 min, 2 min, 4 min\n\n2xx            Delivered\n410 Gone       Stop retrying\n5 attempts     Maximum"
  },
  "close": {
    "tag": "Journey 20 · remember",
    "title": "Resume streams.|Check callbacks.",
    "mode": "end"
  }
});
