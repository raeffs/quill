# The PAT scope is the only guard on a pull request write

A command that writes to a pull request has no confirmation flag, no allow-list
in `.quill.json` and no quill rule about who may write. Quill sends the write,
and the server accepts it when the PAT has the scope. `pr create` worked this
way first, and its reason was that a draft is cheap to undo. That reason does
not hold for a reply, a vote or a label, so this decision does not depend on it.

We refused three guards:

- A confirmation flag. The agent learns to pass it on every call, and then it
  guards nothing.
- An allow-list of repositories. The user already sets that limit where it
  holds: in the scopes of the PAT and in the server's permissions.
- A rule in quill, such as "reply only on a pull request that `@me` wrote". The
  rule must be right every time, and a wrong refusal blocks the purpose of the
  command.

The harness that runs the agent already asks the user before a command that
writes. A second question inside quill repeats it.

The price is that quill cannot stop a wrong write. A reply notifies people and
cannot be unsent. The skill doc therefore states for each write command what
the write costs, and the prerequisites name the narrowest scope the server
accepts for it, so that a user can grant one write without the others.
