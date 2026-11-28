namespace Quill.Core.Actions.PullRequests;

public sealed record PrResolveRequest(int Id, int ThreadId, string Status);
