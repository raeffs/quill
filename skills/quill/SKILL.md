---
name: quill
description: Azure DevOps Server CLI for coding agents. Use when the user asks about work items / backlog items / PBIs / bugs / tasks, about pull requests, or about pipeline runs — reading, listing, creating, updating, pushing, walking the hierarchy, or reading comments, review threads and revisions.
---

# Quill — Azure DevOps Server CLI

Quill reads Azure DevOps Server work items, pull requests and pipeline runs as JSON, writes work items back, and opens pull requests. To edit a work item, pull it into a markdown file, change the file, and push the file back. Work item commands come in two groups: `backlog` keeps the backlog as markdown files that you pull, edit and push, and `wi` reads and creates work items on demand while you implement.

Quill needs the `quill` CLI on PATH, a Personal Access Token in `QUILL_PAT`, and a `.quill.json` config file. Do not check for any of them before you run a command, and do not ask the user for config values. Quill resolves them itself and reports a clear error when one is missing. Read [references/prerequisites.md](references/prerequisites.md) only when a command fails with such an error: it covers the install, the PAT scope each command needs, and the config file.

## Finding the right command

Run `quill --help`, `quill backlog --help`, `quill wi --help`, `quill pr --help`, `quill pipeline --help`, or `quill <group> <command> --help` for syntax, arguments, flags, and defaults. The help output is complete. Do not guess a flag, and do not expect this file to list one.

Pick the group first. Use `backlog` when you maintain the backlog as files: pull an item, edit it, push it back, or create one from a file. Use `wi` when you implement an item and want to read it, find related items, or create one without a file. Use `pr` for pull requests. Use `pipeline` for pipeline runs. Then pick the command from the group's table, and run its help for the rest.

### backlog

| Command | Use it when |
|---|---|
| `backlog pull` | You want to read one work item *and* edit it and push it back. Writes a file and overwrites without asking. |
| `backlog push` | You want to send an edited file back to the server. |
| `backlog create` | You want a new Feature, Product Backlog Item, Bug or Task, described by a markdown file. |

`backlog pull` writes a markdown file with YAML frontmatter, and `backlog push` and `backlog create` read it. Read [references/backlog-file-format.md](references/backlog-file-format.md) before you edit or write such a file. It lists the frontmatter fields, how `tags` and `predecessors` behave on push and create, and how to link to another work item.

### wi

| Command | Use it when |
|---|---|
| `wi view` | You want to read one work item. Nothing is written to disk. |
| `wi list` | You want to find work items by title text, assignee, state or type. For "what is assigned to me", pass `--assignee @me`. |
| `wi tree` | You want to orient yourself under an Epic or Feature. Use `--depth 1` for direct children only. |
| `wi comments` | You want the discussion on a work item. |
| `wi create` | You want a new Feature, Product Backlog Item, Bug or Task under a parent, without a file. |

### pr

| Command | Use it when |
|---|---|
| `pr list` | You want to find pull requests — by branch, by author, or the ones waiting on you (`--reviewer @me`). |
| `pr view` | You want one pull request with its description and its linked work items. |
| `pr threads` | You want the review comments on a pull request, with the file and the line the code sits on now. |
| `pr revisions` | You want to know what changed since you last reviewed. Lists one row per push, with the commits git needs to diff them. |
| `pr checks` | You want to know whether a pull request can merge, and if not, why. Prints a `verdict` and the checks that gate the merge, build validation included. |
| `pr create` | You finished a branch and want a pull request open on it. Opens a draft. |
| `pr edit` | The title or the description of a pull request is wrong and you want to correct it. |
| `pr reply` | You fixed or answered what a review thread asks and want to say so on the thread. |
| `pr resolve` | You want to set the status of a review thread: to resolve it or to reopen it. |
| `pr vote` | You want to cast or reset your vote on a pull request. |

### pipeline

| Command | Use it when |
|---|---|
| `pipeline list` | You want a pipeline's ID. Filter by `--name` or `--folder`. |
| `pipeline runs` | You want a run's ID: the newest runs of a pipeline, a branch, or the failed ones. |
| `pipeline view` | You want one run. Add `--with-stages` for its stages, jobs, tasks and the issues each task reported. |
| `pipeline log` | You want the log of a job or task. Take `logId` from `pipeline view --with-stages`. Add `--start-line` and `--end-line` for a range, or `--tail` for the last lines. |
| `pipeline trigger` | You pushed a branch and want a run on it. Prints the run; follow with `pipeline wait`. |
| `pipeline wait` | You want to block until a run completes and read its result. |
| `pipeline cancel` | You want to stop a run you no longer need. |
| `pipeline retry` | A run failed and you suspect it is flaky. Reruns the failed jobs on the same run ID. |
| `pipeline tests` | You want to know which tests failed in a run. Add `--with-results` for message and stack trace. |

## Gotchas

These are the things the help output and a successful run do not tell you.

- `backlog push` succeeds only when the work item's state is in `allowedStates` and the item is assigned to the authenticated user.
- `backlog push` reads the work item first. When it removes a predecessor, it sends the revision it read with the update. If someone changes the work item between the read and the update, the server answers 412 and quill exits 1 with the server's message, such as `VS403351: Test Operation for path /rev failed. (412)`. For this exit 1, run the same push again. Do not change the file first.
- `backlog push` updates the work item first and adds the links from the description after that. When a push fails, the title, the description, the tags and the predecessors can already be on the server, and some links can be missing. Fix the cause that the message gives, then run the same push again: it sends the same values and adds only the links that are missing.
- `backlog create` needs frontmatter with `id: 0`, a `title`, a `type` of `Feature`, `Product Backlog Item`, `Bug` or `Task`, and a `parentId`. The parent must exist and be assigned to the authenticated user, and its type must fit the hierarchy: a Feature needs an Epic parent, a Product Backlog Item or Bug needs a Feature parent, and a Task needs a Product Backlog Item or Bug parent. The parent's state does not matter. On success quill rewrites the file with the server-assigned ID.
- `wi create` checks only the parent's type against the same hierarchy. The parent may be assigned to anyone and be in any state.
- `wi create` leaves the new item unassigned unless you pass `--assignee`. `backlog create` assigns it to the authenticated user unless you pass `--assignee`.
- `--reviewer`, `--author` and `--assignee` accept `@me`, a display name, a unique name such as `CONTOSO\jdoe`, or an email address. The match is exact, so `Jane` does not find `Jane Doe`.
- `--reviewer` also accepts a group, by its bare name or its scoped name such as `[Fabrikam]\Contoso Platform`. `--author` and `--assignee` do not.
- `--reviewer <group>` returns only the pull requests where the group itself is attached. An empty result does not mean that nothing waits on its members. Ask for each person when you need that answer.
- `--reviewer @me` does not cover the groups you belong to. Name each group in its own call.
- On `--author` and `--assignee`, a value that matches nobody exits 1, and a value that matches several people exits 1 and lists each display name with its unique name. Pass the unique name.
- On `--reviewer`, the value must match exactly one person or group. A value that matches several groups, or a person and a group, exits 1 and lists each candidate. Pass the unique name or the scoped name.
- `wi create` takes a repeatable `--tag`, one value per flag. A tag must not contain `;` or `,` or be empty, and a bad value exits 3 before any request.
- `wi create` takes a repeatable `--predecessor`, one ID per flag. A value that is not a positive integer, or a repeated ID, exits 3 before any request. The server rejects missing targets and cycles, which exits 1 and creates nothing.
- `backlog create` and `wi create` give the new item its parent's area and iteration.
- When `wi create` or `backlog create` fails with a message that starts `Created work item N, but`, the work item exists, whatever the exit code. Do not create it again. Run `wi view N` to read it. When the message says `linking it to 12, 15 failed`, the work item lacks the links to work items 12 and 15, and it has every other link that the description names. Fix the cause first. After `backlog create`, the file already holds the ID: run `backlog push <file>` to add the links. After `wi create`, run `backlog pull N <file>` and then `backlog push <file>`. When `backlog create` says `writing the file failed`, the file does not hold the ID, and quill added no link. Fix the cause that the message gives first: `backlog pull N <file>` fails the same way until you do. Then run `backlog pull N <file>` to write the ID into the file, and `backlog push <file>` to add the links. `backlog push` works only when the work item is assigned to you and its state `New` is in `allowedStates`. When it is not, tell the user which links are missing.
- A bare `wi list` exits with code 3. Pass at least one of `--title`, `--assignee`, `--state` or `--type`. There is no implicit `@me`.
- `wi list` has no `--skip`, unlike `pr list`. When you get exactly `--limit` rows, widen `--limit` or narrow the filter.
- `pipeline list` and `pipeline runs` have no `--skip`, unlike `pr list`. When you get exactly `--limit` rows, widen `--limit` or narrow the filter.
- Quill never reads the working copy, so no `--branch` means "the pipeline's default branch" on `pipeline trigger` and "every branch" on `pipeline runs`. Run git yourself: `--branch "$(git rev-parse --abbrev-ref HEAD)"` in bash, `--branch (git rev-parse --abbrev-ref HEAD)` in PowerShell.
- `--parameter` sends every value as a string. Object and list parameters are not supported. A parameter or stage name the YAML does not declare is a server rejection, exit 1.
- When `pipeline trigger` fails with a message that starts `Queued run N, but reading it failed`, the run exists, whatever the exit code. Do not trigger again. Run `pipeline wait N` or `pipeline view N`.
- `pipeline wait` polls every 10 seconds and gives up after `--timeout` seconds, 600 by default. The last poll can end up to 30 seconds after `--timeout`, so set your harness timeout at least 40 seconds above it: a harness kill leaves you with no output. On timeout the row's `status` still reads `inProgress` and the exit code is 0; call `pipeline wait` again with the same ID.
- A completed run exits 0 whatever its `result`. Read `result`, not the exit code.
- `pipeline retry` reruns the failed jobs and the jobs downstream of them as a new attempt on the same run ID. The returned row reads `notStarted` until an agent picks up the jobs. Follow with `pipeline wait <runId>`. Retry on a run still in progress is a server rejection, exit 1.
- To diagnose a failure, run `pipeline view <runId> --with-stages`, select the tasks with `.stages[].jobs[].tasks[] | select(.result == "failed")`, and read their `issues` first. Each issue's `line` is the `##[error]` line in that task's log; the cause sits above it. Then open `pipeline log <runId> <logId> --start-line <line minus some lines> --end-line <line>`.
- `pipeline log` counts lines from 1, and both ends of a range are inclusive. `startLine` and `endLine` are the numbers of the first and last line printed, so `lines[i]` is line `startLine + i`. A range past the end prints `lines: []` with both keys `null`. `--tail` sends one extra request.
- A run can fail with every test passed. Read `pipeline tests` before you blame the tests, and read the failed task's issues for the rest.
- `pipeline tests --with-results` returns `Failed` results by default. `--outcome Passed` returns rows with `null` `message` and `stackTrace`.
- `failed` on a test run counts unanalysed failures only. It drops when someone marks a failure as analysed in the web UI.
- `pipeline tests` prints `[]` for a run without tests and for an unknown run ID alike. `pipeline view` reports a missing run.
- `pipeline tests --with-results` returns at most 1000 results per test run without `--limit`. When a test run returns exactly `--limit` results, page with `--skip` or widen `--limit`.
- On `pr checks`, a `Build` check's `context.buildId` is the run ID. Call `pipeline view <buildId> --with-stages` for the run and its failed tasks. `context.buildIsNotCurrent` and `context.isExpired` tell you the check ran against code that is gone. `context` is `null` while the check is `queued`.
- On `pr checks`, `verdict` is `blocked` when someone must act: the author, a reviewer or an administrator. A draft, a failed merge attempt (`mergeStatus` `conflicts` or `failure`), and a blocking check at `rejected` or `broken` all give `blocked`. It is `waiting` when nothing remains but to wait for a blocking check or the merge attempt. It is `ready` when nothing blocks the merge, and `null` when the pull request is not active. When a check causes `blocked`, read the rejected rows to see who must act. A reviewer policy that waits for approvals can read `rejected`.
- The `verdict` does not see staleness. A `blocked` verdict can rest on a `Build` check whose `context.buildIsNotCurrent` or `context.isExpired` is true. Read the row before you debug the failure.
- A check is not a CI run. `pr checks` also carries reviewer minimums, work item links and comment requirements. Filtering for the build and reporting "all checks passed" is wrong.
- `issues` lists the first ten errors and the first ten warnings of a task. `errorCount` and `warningCount` count them all.
- A pipeline without a `stages:` block has one stage named `__default`.
- A job with `tasks: []` did not run. Its `result` says why: `skipped` for a condition, `failed` for an error before it started, for example a template expansion error. A failed one can have a `logId` that holds the error. On a run in progress, `result: null` means the job has not started yet.
- A job has its own `issues`. A canceled, timed-out or lost job reports there, not on a task. When a job failed and none of its tasks did, read the job's `issues`.
- The last stage can have `name: null`. It holds the job the server runs after all stages, for example `Finalize build`. You cannot skip it with `pipeline trigger --skip-stage`.
- `wi list` does not validate `--state` and `--type` values against `.quill.json`. A typo returns `[]` rather than an error.
- `wi list` silently omits items that fail to load. It is a discovery list, not a structural view.
- `wi view` and `wi create` always print `tags` as an array, `[]` when the item has none. `wi list` rows do not carry `tags`, so call `wi view` for them.
- `wi view` and `wi create` always print `predecessors` as an array of IDs, `[]` when the item has none. `wi list` rows do not carry `predecessors`, so call `wi view` for them.
- `wi tree` and the `workItems` array of `pr view` emit error stubs instead of failing the whole call: `{"id": 99999, "error": "unreadable"}` for a 403 or 404 on one item, `{"id": 99999, "error": "batch-failed"}` when a sub-batch fails.
- In `wi tree`, a bare `{"id": 99999}` node means the child was clipped by `--depth`, not that it has no children. A fetched node with no children has `"children": []`.
- `wi tree` walks parent-child relations only. It does not follow `Related` links.
- `pr list` and `pr view` name votes: `approved`, `approvedWithSuggestions`, `waitingForAuthor`, `rejected`, `noVote`. `myVote` and every `reviewers[].vote` of `pr view` carry one of those names. `myVote` is `null` when the authenticated user is not a reviewer — a different fact from `noVote`. `myIsRequired` is `null` in the same case.
- The `votes` counts fold `approvedWithSuggestions` into `approved`, because the suggestions live in the threads. They skip container reviewers — a group attached as a reviewer casts no vote of its own, and counting it would inflate `noVote`.
- `lastMergeSourceCommit` and `lastMergeTargetCommit` on `pr view` are the two commits of the last merge attempt. They are not merge bases. To diff the pull request in a clone, use three dots: `git diff <lastMergeTargetCommit>...<lastMergeSourceCommit>`. A two-dot diff includes commits the pull request does not contain.
- Both commits go stale. The server repeats the merge attempt each time either branch moves, so a push after your last `pr view` leaves you holding an old pair. Call `pr view` again rather than diff the wrong pair. Both keys are `null` before the first merge attempt.
- `pr list` returns draft pull requests, marked `isDraft`. No flag excludes them. Filter on the key.
- `pr list` has no default `--reviewer`. A bare call returns every active pull request in the project.
- `pr list` returns a bare JSON array with no `hasMore`. Fewer rows than `--limit` means you reached the end. Exactly `--limit` rows means ask again with a larger `--skip`.
- A `--skip` walk is not a snapshot. The list is live and newest-first, so a pull request created part-way through shifts the rest down a place: you can be served one row twice, or miss one. Widen `--limit` instead when you need a stable set.
- Quill never reads the working copy, so no flag means "the branch I am on". Run git yourself: `--source-branch "$(git rev-parse --abbrev-ref HEAD)"` in bash, `--source-branch (git rev-parse --abbrev-ref HEAD)` in PowerShell.
- The list response truncates every description to 400 characters, so `pr list` omits the key entirely. Call `pr view` for the description.
- `labels` holds active label names only, and is `[]` when a pull request carries none. `mergeStatus` is the Azure DevOps status verbatim, `null` when the server sends none.
- `author` is `null` on a comment whose identity no longer resolves, for example a deleted user. `modifiedDate` is `null` until someone edits the comment.
- `pr threads --status` takes `active`, `fixed`, `wontFix`, `closed`, `byDesign` or `pending`, spelled exactly so. Any other value exits 3. A thread without a status prints `"status": ""`, and no `--status` value selects it: omit the flag and read the rows.
- `startLine` and `endLine` of `pr threads` name the line at the head of the source branch, not the line the reviewer pointed at. `origStartLine`, `origEndLine`, `origStartColumn` and `origEndColumn` name the reviewer's own anchor. Compare the two to see whether the code moved.
- The `text` of a `pr threads` comment and the `description` of `pr view` are the author's Markdown, unchanged. Quill does not trim them, and a work item URL in them stays a URL. The `[Type: Title](#id)` link form appears only in work item text.
- `positionState` says how far to trust `startLine`. Under `current` the reviewer commented on the latest revision. Under `tracked` Azure DevOps followed the code and found it. Under `deleted` the code is gone, and `startLine` marks where it was. Under `unverified` Azure DevOps tracked nothing, so open the file before you act. All four keys are `null` on a thread with no file.
- `origFilePath` appears only when the file was renamed after the reviewer commented. It is absent otherwise, not `null`.
- The columns belong to the original position alone. Azure DevOps drops the character range when it re-tracks an anchor, so a tracked thread reports `origEndColumn: null`.
- Quill does not read the file to check a line it prints. On `unverified` it reports the stale line rather than no line. The Azure DevOps web UI shows the same stale line, so comparing the two proves nothing.
- `pr revisions` lists one row per push, newest first. It takes no flags. Every row carries the three commits git needs, because no quill command follows this one.
- `commonCommit` is the merge base and the only correct diff base for a revision. `targetCommit` is the target branch head at that moment, and the two differ on most revisions. Diffing against `targetCommit` shows you commits the author never wrote.
- To compare two revisions, always use `range-diff`, never a plain diff between the two `sourceCommit` values. Compare each revision against its own base:

  ```bash
  git range-diff <commonCommit of older>..<sourceCommit of older> <commonCommit of newer>..<sourceCommit of newer>
  ```

- An older `sourceCommit` may be missing from your clone. A force push leaves it unreachable from every remote ref, so a plain `git fetch` skips it and git reports `fatal: bad object`. Fetch it by SHA: `git fetch origin <sourceCommit>`. The server serves it.
- To answer "what changed since I last reviewed", read `pr threads` for the date of your last comment. Take the newest `pr revisions` row created before that date, and `range-diff` it against the newest row of all. Comparing only the rows created after your comment skips the revision you actually read.
- `pr create` always opens a draft. There is no `--draft` and no `--publish`. A draft runs no build validation, accepts no votes, and gains no reviewer a branch policy would require. Nothing starts and nobody hears about it until a human publishes it in the web UI.
- `pr create` takes flags, not a file — except `--description-file`, which takes a path or `-` for stdin. Unlike `backlog create`, there is no frontmatter file.
- The server caps a description at 4000 characters and rejects a longer one with `code: 1`. It does not truncate. Quill passes the server's message through, so read the `error` string before you shorten the description and run `pr create` again.
- `--target-branch` is optional. Without it quill reads the repository and uses its default branch, which costs one extra request. Pass the flag to skip it.
- The output is the `pr view` row without `workItems` and `threads`. Both keys are absent, not `null` — quill did not look, because each costs another request. Call `pr view` for them.
- `mergeStatus` is `queued` on every `pr create`. The server has not finished the merge attempt yet, and `lastMergeSourceCommit` and `lastMergeTargetCommit` belong to that unfinished attempt. Call `pr view` for a settled merge status.
- `myVote` and `myIsRequired` are `null` on `pr create`. You are the author, so you are not a reviewer, and a draft gains no policy-required reviewer.
- A pull request already open on the same branch pair fails with `TF401179` and exit 1. Quill does not check first and does not return the existing one. Recover with `pr list --source-branch <branch>`.
- `pr create` has no confirmation flag and no allow-list. The PAT scope is the only boundary. Opening a draft is cheap to undo.
- `pr edit <pr-id> [--title <text>] [--description-file <path>]` changes the title, the description or both, and prints the pull request. `--description-file` takes a path or `-` for stdin. One of the two flags is required. A flag you omit leaves its field alone.
- An edit replaces the whole field, and the server keeps no copy of the old text. Run `pr view` first, and keep the old description if you may need it.
- An empty or whitespace-only description file clears the description. An empty or whitespace-only `--title` exits 3.
- Quill does not check its own write. Read `title` and `description` in the output of `pr edit`. The server cuts a title over 400 characters and reports no error. It rejects a description over 4000 characters with `code: 1` and changes nothing.
- A pull request description is markdown. Write `#123` to name work item 123. The `[text](#123)` form of the backlog files does not work here. An edit does not change the linked work items of the pull request.
- The output of `pr edit` is the `pr view` row without `workItems`, `threads`, `myVote` and `myIsRequired`. All four keys are absent, not `null`. Call `pr view` for them.
- The server refuses an edit of an abandoned or a completed pull request with `code: 1`. It accepts an edit of a draft and of an active pull request.
- An edit makes no revision and leaves no thread on the pull request. `pr edit` has no confirmation flag and no allow-list. The PAT scope is the only boundary.
- `pr reply <pr-id> <thread-id> --text-file <path>` adds a reply to the end of a review thread and prints the new comment, in the shape of one `comments` element of `pr threads`. `--text-file` takes a path or `-` for stdin. There is no `--text` flag. An empty text exits 3.
- A reply cannot be unsent, and it notifies people by mail. By default the server notifies the author of the pull request and the people who commented on it. `pr reply` has no confirmation flag and no allow-list either. The PAT scope is the only boundary.
- Quill sends the text of a reply as it is, and the server reads it as Markdown. Write `#123` to link work item 123. The `[text](#123)` form of the backlog files does not link here.
- `pr reply` does not resolve the thread. The thread keeps its status.
- Take the thread ID and the pull request ID of `pr reply` from the same `pr threads` call, and use no other thread ID. The server does not check that the thread belongs to the pull request: it posts the reply to the thread, whatever pull request the command names. The server also accepts a reply on a system thread. `pr threads` hides those threads and the web UI does not show the reply, so nobody reads it.
- An unknown thread ID exits 1 with the server's message. The server accepts a reply on a completed pull request.
- `pr resolve <pr-id> <thread-id> --status <status>` sets the status of one review thread and prints `id`, `status` and `lastUpdatedDate`, as a `pr threads` row names them. `status` is the status that the server stored.
- `--status` of `pr resolve` takes the spelling that `pr threads` prints: `active`, `fixed`, `wontFix`, `closed`, `byDesign` or `pending`. Any other value, and a missing `--status`, exits 3.
- `pr resolve --status active` reopens a thread.
- `pr resolve` posts no text. Call `pr reply` when you have something to say.
- A status change leaves no comment and no system thread on the pull request, and you can set the status back. `pr resolve` has no confirmation flag and no allow-list. The PAT scope is the only boundary.
- Take the thread ID and the pull request ID of `pr resolve` from the same `pr threads` call, and use no other thread ID. The server does not check that the thread belongs to the pull request, and it accepts a status on a system thread, which `pr threads` hides.
- An unknown thread ID exits 1 from `pr resolve`.
- The server accepts a status on a completed or an abandoned pull request, and it accepts a status that the thread already has.
- `pr vote <pr-id> --vote <vote>` sets the vote of the authenticated user on one pull request and prints `id`, `myVote` and `myIsRequired`. `myVote` is the vote that the server stored.
- `--vote` takes the spelling that `myVote` prints: `approved`, `approvedWithSuggestions`, `waitingForAuthor`, `rejected` or `noVote`. Any other value, and a missing `--vote`, exits 3. `--vote noVote` resets the vote.
- The vote stands under the name of the person who owns the PAT. Each vote that changes the stored vote adds a system thread to the pull request, and every reader sees it. An approval can satisfy a branch policy, and it can complete a pull request that has auto-complete set.
- `pr vote` sets only the vote of the authenticated user. It adds that person as an optional reviewer when the pull request does not list them. The vote also shows on each group reviewer that the person belongs to.
- An approving vote counts for the pull request as it stands now. Run `pr vote --vote approved` again after a push to approve the new revision. Each such run adds a system thread, also when the vote already reads `approved`.
- A required reviewer stays required after `pr vote`. A vote other than `noVote` clears the attention flag of the reviewer.
- The server refuses a vote on a draft with `code: 1`, except `noVote`. It refuses each vote on an abandoned or a completed pull request with `code: 1`. It accepts a vote on a pull request that the authenticated user wrote.
- `pr vote` checks its own write. When the server answers and stores another vote, the command exits 1 and names the vote that the server left.
- `pr vote` has no confirmation flag and no allow-list. The PAT scope is the only boundary.

## Exit codes

| Code | Meaning | Do next |
|------|---------|---------|
| 0 | Success | |
| 1 | Rejected: the server or a quill rule refused the request because of what the server holds. This includes an ID that does not exist. | Change what you ask for. |
| 2 | Unavailable: no usable answer from the server. | After a command that writes, check first whether the write happened, as the bullet below the table says. Otherwise run the same command again. If the same failure comes back, stop and tell the user. |
| 3 | Usage: the command line, the config or a file is wrong. | Fix what you wrote. |
| 4 | Defect: quill hit a case it does not handle. | Stop. Suggest that the user reports a bug, with the text from stderr. |
| 5 | Denied: the server refused the PAT. | Stop. Tell the user to check the PAT and its scopes. |

- Exit 2 does not prove that a write failed. The server can do the write and still send no usable answer. These commands write: `wi create`, `backlog push`, `backlog create`, `pr create`, `pr edit`, `pr reply`, `pr resolve`, `pr vote`, `pipeline trigger`, `pipeline cancel` and `pipeline retry`. After exit 2 from one of them, check the server before you run it again: `wi list --title` for a new work item, `wi view` for a push, `pr list --source-branch <branch>` for a new pull request, `pr view <pr-id>` for an edit, `pr threads <pr-id>` for a new reply or a thread status, `pr view <pr-id>` and its `myVote` for a vote, `pipeline runs` for a new run, and `pipeline view <runId>` for a cancel or a retry. Run the command again only when the write did not happen. A second run of the same `pr edit` or the same `pr vote` does no harm.
- When the message of an exit 2 ends with `Retry after N seconds.`, or `Retry after 1 second.`, the server asked for that pause. Wait that long before you run the command again.
- Exit 2 also covers causes that no second try fixes: a refused connection, a wrong host name, a TLS failure, or a server fault that stays.
- Exit 130 and exit 143 are not failure modes. A signal stopped quill: 130 after an interrupt such as Ctrl+C, 143 after a termination by the harness. Quill prints no error row. After a command that writes, the write may have happened: check as after exit 2.

When the command line itself is wrong, such as a missing argument or an ID below 1, quill reports a usage error on stderr: text with exit 3 and no JSON row. Every other failure prints `{"error": ..., "code": ...}` to stdout. Quill can also print a warning on stderr while a command succeeds, for example when it cannot look up a linked work item. Stdout then still holds only the JSON row.
