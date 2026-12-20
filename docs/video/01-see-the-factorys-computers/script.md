# 01 · See the factory's computers

Every computer in a Tutti factory, in one place. This is the Computers panel, on the factory page.

A network ring draws each computer as a node around the count of running jobs, with lines from this computer to the peers running work.

Under the ring, a table lists each computer: its name, its status, what it's running, and the slots in use.

Every two seconds, each node announces itself over encrypted multicast. Seven seconds of silence makes a peer suspect. Fifteen makes it offline.

An offline peer shows when it was last seen. A paused peer isn't taking new jobs, and an incompatible one is asked to update Tutti.

In the browser, the peers store reloads whenever the peers scope changes, so the panel follows every peer live, without a reload.

Click a running job's title, and its detail opens.

That's journey thirteen. Tutti: a software factory of computers on your local network.
