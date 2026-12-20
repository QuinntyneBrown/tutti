# 18 · Connect a client program

Give your build script its own identity. That way, you can retire its access without disrupting another program.

On the computer that will receive requests, open Clients and network. Go to Clients, then choose New client.

Choose a name you will recognize later, like Build script. Select Create token when you are ready to store the value.

Tutti shows the token once and stores only a hash. Copy it directly into a secret store and supply it through the environment.

Send the token as a bearer credential on each request. First, call the client endpoint and check the returned name and identifier.

Rename the client if its purpose changes. Revoke it if the credential leaks. Access stops immediately, while submitted jobs keep running.

Use one token per program and test it against the computer that issued it.
