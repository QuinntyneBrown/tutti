# 02 · Create a factory

A Tutti factory starts with one computer and one name. Here's what happens when you create one.

On the welcome page, choose Create a factory, type a name, and press Create factory.

The name must be one to sixty-four characters. An empty name is flagged under the field, and nothing is created.

Tutti generates a two hundred fifty six bit secret from a secure random source, and derives the factory's ID from it with HKDF.

The secret lives only in the computer's credential store, like the Keychain or Windows Credential Manager. Never in the database, the logs, or the config.

Open Settings to find the join code. It carries the factory's name and secret, so share it only with people you trust.

On the API, a new factory answers two oh one, Created. A computer already in a factory gets four oh nine, Conflict.

That's journey two. Next, other computers join with the code.
