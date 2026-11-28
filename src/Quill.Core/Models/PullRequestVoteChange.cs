namespace Quill.Core.Models;

public sealed record PullRequestVoteChange(int Vote, bool IsReapprove, bool KeepRequired);
