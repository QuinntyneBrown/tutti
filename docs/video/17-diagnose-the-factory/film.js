// J17 · Diagnose the factory
import { journey } from '../assets/journey.js';

journey({
  "open": {
    "tag": "Journey 17",
    "title": "Diagnose|the factory",
    "mode": "single"
  },
  "health": {
    "tag": "Read-only check",
    "title": "Inspect the|health report",
    "host": "Terminal",
    "code": "curl -sS https://tutti.local/api/health"
  },
  "mesh": {
    "tag": "Health · interpretation",
    "title": "Read the individual checks",
    "cards": [
      [
        "Storage",
        "Unhealthy storage triggers HTTP 503."
      ],
      [
        "Mesh",
        "Check whether another member is online."
      ],
      [
        "Agents",
        "Check for an installed agent and probe failures."
      ]
    ]
  },
  "profiles": {
    "tag": "Settings · paths hidden",
    "title": "Check agent|availability",
    "shot": "agents"
  },
  "counts": {
    "tag": "Read-only check",
    "title": "Measure the|workload",
    "host": "Terminal",
    "code": "curl -sS https://tutti.local/api/metrics\n\n# Look for\njobs\nmesh_peers\njob_duration_seconds"
  },
  "audit": {
    "tag": "Job details · private text hidden",
    "title": "Locate the run in time",
    "shot": "history"
  },
  "logs": {
    "tag": "Daily logs · field guide",
    "title": "Trace the delay",
    "cards": [
      [
        "When",
        "Timestamp, level and category."
      ],
      [
        "Where",
        "Node ID and peer ID when relevant."
      ],
      [
        "Which run",
        "Job ID for events related to a job."
      ]
    ]
  },
  "close": {
    "tag": "Journey 17 · remember",
    "title": "From factory|to one job",
    "mode": "end"
  }
});
