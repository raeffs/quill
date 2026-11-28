namespace Quill.Core.Models;

public sealed record PullRequestThreadStatusChange(int Id, string Status, DateTimeOffset LastUpdatedDate);
