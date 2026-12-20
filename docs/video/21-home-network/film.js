// J21 · Use Tutti from a phone, tablet or another computer
import { journey } from '../assets/journey.js';

journey({
  "open": {
    "tag": "Journey 21",
    "title": "Connect from|another device",
    "mode": "join"
  },
  "switch": {
    "tag": "Network · Who can connect",
    "title": "Allow home|devices",
    "shot": "access",
    "note": "Internet connections stay blocked."
  },
  "copy": {
    "tag": "Network · address hidden",
    "title": "Use the network address",
    "shot": "address",
    "note": "Example  https://studio.local:7443"
  },
  "cert": {
    "tag": "Network · Certificate",
    "title": "Verify the fingerprint",
    "shot": "certificate"
  },
  "trust": {
    "tag": "Trust the certificate",
    "title": "Follow the steps for your device",
    "shot": "trust"
  },
  "origins": {
    "tag": "Web app · example",
    "title": "Allow the|app’s origin",
    "host": "Two addresses on the same network",
    "code": "Allowed web origin\nhttps://kitchen.local:5173\n\nTutti server\nhttps://studio.local:7443"
  },
  "test": {
    "tag": "From the second device · example",
    "title": "Check the|connection",
    "host": "Authenticated request",
    "code": "GET https://studio.local:7443/api/client\nAuthorization: Bearer <token>\n\n# Example fallback host\nhttps://192.168.1.20:7443"
  },
  "close": {
    "tag": "Journey 21 · remember",
    "title": "Trust the device.|Limit access.",
    "mode": "end"
  }
});
