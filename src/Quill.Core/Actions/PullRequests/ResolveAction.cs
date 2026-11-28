using Quill.Core.Models;

namespace Quill.Core.Actions.PullRequests;

public static class ResolveAction
{
    public static async Task<PullRequestThreadStatusResult> RunAsync(
        IAzureDevOpsPullRequestClient pullRequests,
        PrResolveRequest request,
        CancellationToken cancellationToken)
    {
        var pullRequest = await pullRequests.GetByIdAsync(request.Id, cancellationToken);
        var change = await pullRequests.SetThreadStatusAsync(
            request.Id,
            pullRequest.RepoName,
            request.ThreadId,
            request.Status,
            cancellationToken);

        return PullRequestThreadResultBuilder.BuildStatus(change);
    }
}
