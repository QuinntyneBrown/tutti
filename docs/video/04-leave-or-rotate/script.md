# 04 · Leave a factory or rotate its secret

Sometimes a computer needs to leave, or the whole factory needs a fresh secret. Journey four covers both.

Leaving from Settings stops this computer syncing with the factory. A job running here goes back to the queue for another computer.

The computer broadcasts Leave, and peers mark it offline within a second. Its secret is deleted, and its local ledger is cleared.

Any member can rotate the secret. The new one is sent to every online peer, sealed with the old key, and the factory gets a new ID.

For sixty seconds, the old key is still accepted. After that, it's rejected.

A computer that was offline during the rotation can't read the factory anymore. It's asked for a new join code.

That's journey four. Leave cleanly, and rotate whenever a code may have leaked.
