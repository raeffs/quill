namespace Quill.Core.Actions.PullRequests;

public sealed record PrEditRequest(int Id, string? Title, string? Description);
