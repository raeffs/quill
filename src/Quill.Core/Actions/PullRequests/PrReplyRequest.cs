namespace Quill.Core.Actions.PullRequests;

public sealed record PrReplyRequest(int Id, int ThreadId, string Text);
