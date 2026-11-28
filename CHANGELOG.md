# Changelog

## [Unreleased]

### Added

- `quill pr checks`: Prints a `verdict`: `blocked`, `waiting`, `ready`, or `null`.
- `pr list --reviewer` and `--author`, `wi list --assignee`, `wi create --assignee`, `backlog create --assignee`: Accept `@me`, a display name, a unique name or an email address. A value that matches nobody or several people exits 1.
- `pr list --reviewer`: Accepts a group, by its bare name or its scoped name such as `[Fabrikam]\Contoso Platform`. It returns the pull requests where the group itself is attached, not those of its members.

### Changed

- `pr list --reviewer`: A value that matches one person and also a group now exits 1 and lists both. It used to resolve the person. Pass the unique name or the scoped name.
- Installing needs the .NET 11 SDK. The portable build needs the .NET 11 runtime.
- `backlog create --assigned-to` is now `--assignee`.
- `wi list --assignee`, `wi create --assignee`: Resolve the person first. A value other than `@me` needs the Identity: Read PAT scope.
- `pr list --reviewer`, `--author`, `wi list --assignee`, `wi create --assignee`, `backlog create --assignee`: A blank value exits 3. `backlog create --assignee ""` used to use the current user.
- `pr list` (`--skip`, `--state`), `pr threads --limit`, `wi comments --limit`, `wi tree --depth`: Report a bad value as a usage error on stderr with exit code 3, like the `pipeline` commands, instead of a JSON error row on stdout.
- Every command: The exit code now names the failure mode: 1 Rejected, 2 Unavailable, 3 Usage, 4 Defect, 5 Denied. Exit codes 4 and 5 are new, and many failures changed their exit code.
- `wi create --description-file`, `pr create --description-file`, `backlog create`, `backlog push`: A path that exists but cannot be read, such as a directory, now fails with `Cannot read <path>:` and the reason. It used to fail with `File not found`. The exit code stays 3.
- `pr list`, `pr view`, `backlog push`, `backlog create` and every flag that names a person: Quill saves each person and group it resolves, and the current user, in `people.json` in the user's cache directory and uses the file for 24 hours. A second run sends no identity request. The file is safe to delete.
- `pr threads --status`: A value other than `active`, `fixed`, `wontFix`, `closed`, `byDesign` and `pending` now exits 3 and lists the six values. It used to print `[]` with exit code 0.
- `backlog pull`, `backlog push`, `backlog create` (`file-path`), `wi create` (`--title`, `--description-file`), `pr create` (`--description-file`, `--work-item`), `pipeline trigger --branch`: A blank value, and a `--work-item` below 1, now exit 3 before any request. Some of them used to exit 1 or 4.
- `wi create`, `backlog create`, `backlog push`: A description link to work item 0, such as `[text](#0)`, now exits 3 before any request. It used to reach the server and exit 1.
- Every command: The message of an exit 2 now ends with `Retry after N seconds.`, or `Retry after 1 second.`, when the server sent a `Retry-After` value above zero.
- `wi create`, `backlog create`, `backlog push`: A link failure that the server reports with a status other than 500 keeps the failure mode of its status. Quill used to report it as exit 1 whatever the status.
- Every command: An interruption, such as Ctrl+C, now always exits 130. It could exit 1, the code of a rejected request. A termination signal exits 143.
- Every command: A failure outside the command's own handling now prints the error row and exits 4. It used to exit 1 with no row.
- `wi create`, `backlog create`: When a link from the description fails after the work item exists, the message now starts with `Created work item N, but linking it to 12, 15 failed:`. It names the new work item and each work item that quill did not link. It used to give only the cause.

### Fixed

- `wi create`: After the work item exists, a failure with exit code 4 while quill looks up the work items that the description links to now starts with `Created work item N, but reading it failed:`. The message used to hide the ID.
- `backlog create`: A `type` in another case, such as `bug`, now creates the item under the canonical type, and the rewritten file carries it. The description of a Bug written as `bug` used to land in a field that the bug form does not show.
- `backlog pull` and the commands that print a description or comment now convert a work item link on any host to the `(#id)` form. A link written before a server move used to stay a full URL.
- `wi create`, `backlog create`: After the work item exists, a failure with exit code 4 for an answer with an unknown status now starts with `Created work item N, but`, like the failures with the other exit codes.
- `pipeline trigger`: After the run is queued, a failure with exit code 4 for an answer with an unknown status now starts with `Queued run N, but reading it failed`, like the failures with the other exit codes.
- `pipeline trigger`: Ctrl+C after quill has the id of the queued run no longer stops the read of the run. Quill prints the run, or a failure that names it, when the read completes within two seconds.
- Every command: An answer that quill cannot read now fails with exit code 4 and the text `Cannot read the answer to <METHOD> <path>`. After a work item is created or a run is queued, the message starts with what quill wrote.
- `.quill.json`: A `serverUrl` with a space or braces in its path loads again. It exited 3 since the failure modes change.
- `.quill.json`: A file that quill cannot parse now fails with `Failed to parse <path>:` and the line, the column and the JSON path. The message used to name neither config file and could hold a .NET type name.
- Every command: Log output, such as the warning for a linked work item that quill cannot look up, now goes to stderr. It used to go to stdout, where it could land before, after or inside the JSON row.
- `backlog create`: Quill now writes the new ID to the file before it links the work item. When a link failed, the file used to keep `id: 0`. When quill cannot write the file, it now adds no link.
- `pr threads`, `pr view`: The `text` of a comment and the `description` of a pull request are now the Markdown the author wrote. Quill used to parse them as HTML, which damaged text in angle brackets: `Dictionary<string, T>` came out as `Dictionary<string, t="">` with closing tags after it. Quill no longer trims the text, and no longer rewrites a work item URL in it to `[Type: Title](#id)`.

## [2.2.0]

### Added

- `quill pipeline list`: Lists pipelines.
- `quill pipeline runs`: Lists pipeline runs.
- `quill pipeline view`: Prints one pipeline run.
- `quill pipeline log`: Prints a pipeline log.
- `quill pipeline trigger`: Queues a pipeline run.
- `quill pipeline wait`: Waits until a pipeline run completes.
- `quill pipeline cancel`: Cancels a pipeline run.
- `quill pipeline retry`: Reruns the failed jobs of a pipeline run.
- `quill pipeline tests`: Lists the test runs of a pipeline run.
- `quill pr checks`: Prints the policy evaluations that gate a pull request.

## [2.1.0]

### Added

- `quill backlog create`, `quill wi create`: Create a Feature under an Epic.
- `quill backlog pull`, `quill backlog push`, `quill backlog create`: Support for `tags` and `predecessors` in the frontmatter.
- `quill wi create`: Takes a repeatable `--tag` and `--predecessor`.
- `quill wi view`, `quill wi create`: Print `tags` and `predecessors`.

### Changed

- `quill backlog create`, `quill wi create`: A new work item takes its parent's area path.

## [2.0.0]

### Added

- `quill wi create`: Creates a Product Backlog Item, Bug or Task under a parent.

### Changed

- `quill backlog pull`, `quill backlog push`, `quill backlog create`: Moved from the `wi` group.
- `quill wi view`: `--with-children` combines with any other flag.
- `quill wi list`: Takes `--title` to match title words. `--assignee` no longer defaults to `@me`.
- `quill backlog create`: The parent must fit a fixed type hierarchy.
- `quill backlog create`: Accepts `type: Task`.

### Removed

- `quill wi view`: No longer offers `--markdown`. Use `quill backlog pull` instead.
- `quill wi search`: Use `quill wi list --title` instead.
- `quill wi create-task`: Use `quill wi create --type Task` instead.
- `.quill.json`: `allowedParentStates` is no longer read.

## [1.2.0]

### Added

- `quill pr create`: Opens a pull request as a draft. Takes `--repo`, `--source-branch` and `--title`, an optional `--target-branch` that defaults to the repository's default branch, a `--description-file` that reads a path or stdin, and a repeatable `--work-item`.

### Fixed

- A command that fails now exits with the code it reports, rather than 0.

## [1.1.0]

### Added

- `quill pr list`: Filter pull requests with `--source-branch` and `--target-branch`.
- `quill pr list`: Allow paging using `--skip N` alongside `--limit`.
- `quill pr list / view`: Include `mergeStatus`, `labels` and `votes`.
- `quill pr view`: Includes `lastMergeSourceCommit` and `lastMergeTargetCommit`.
- `quill pr revisions`: Lists revisions of a pull request.

### Changed

- `quill pr list`: Returns draft pull requests.
- `quill pr list`: `--reviewer` no longer has a default.

### Removed

- `quill pr view`: No longer offers `--with-diff-stats`.

### Fixed

- A pull request payload without a `reviewers` key no longer crashes `quill pr list` and `quill pr view`.

## [1.0.0]

### Added

- First public release on nuget.org as `Raeffs.Quill`, with Native AOT packages for `linux-x64` and `win-x64` and a framework-dependent fallback.
