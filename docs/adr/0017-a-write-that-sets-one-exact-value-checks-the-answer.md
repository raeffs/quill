# A write that sets one exact value checks the answer

Azure DevOps can answer a write to a pull request with 200 and leave a key
alone. `pr publish`, `pr abandon`, `pr reactivate`, `pr retarget` and `pr vote`
each set one key to one exact value. After the write, each reads that key from
the answer. When the key does not hold the value quill sent, the command fails
as Rejected and says what the server left alone.

ADR 0011 allows this. The answer to the write holds the key, so quill sends no
request to feed the judgement.

The command therefore names a goal state. It succeeds when the answer shows
that state, also when the pull request was in it before.

`pr edit` does not check. The server may trim a title or change the line
endings of a description, and quill cannot tell such a change from a refusal.
A check there would fail a write that landed, so the agent reads the row.

The price is that quill trusts the answer to the write. If the server reports a
value that it did not store, quill reports a success that did not happen. A
second read would catch that, and ADR 0011 forbids it.
