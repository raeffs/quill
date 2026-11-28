using Quill.Core.Models;

namespace Quill.Core.Actions.PullRequests;

public static class ReplyAction
{
    public static async Task<PullRequestCommentResult> RunAsync(
        IAzureDevOpsPullRequestClient pullRequests,
        PrReplyRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Text))
        {
            throw new UsageException("The reply text is empty.");
        }

        var pullRequest = await pullRequests.GetByIdAsync(request.Id, cancellationToken);
        var comment = await pullRequests.ReplyAsync(
            request.Id,
            pullRequest.RepoName,
            request.ThreadId,
            request.Text,
            cancellationToken);

        return PullRequestThreadResultBuilder.BuildComment(comment);
    }
}
