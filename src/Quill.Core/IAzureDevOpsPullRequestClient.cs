using Quill.Core.Models;

namespace Quill.Core;

public interface IAzureDevOpsPullRequestClient
{
    Task<IReadOnlyList<PullRequest>> ListAsync(
        PullRequestListQuery query,
        CancellationToken cancellationToken = default);

    Task<PullRequest> GetByIdAsync(int prId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PolicyEvaluation>> GetPolicyEvaluationsAsync(
        string projectId,
        int codeReviewId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PullRequestThread>> GetThreadsAsync(
        int prId,
        string repo,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PullRequestRevision>> GetRevisionsAsync(
        int prId,
        string repo,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<int>> GetWorkItemRefsAsync(
        int prId,
        string repo,
        CancellationToken cancellationToken = default);

    Task<PullRequest> CreateAsync(
        PullRequestCreateRequest request,
        CancellationToken cancellationToken = default);

    Task<PullRequest> EditAsync(
        int prId,
        string repo,
        PullRequestEdit edit,
        CancellationToken cancellationToken = default);

    Task<PullRequestComment> ReplyAsync(
        int prId,
        string repo,
        int threadId,
        string content,
        CancellationToken cancellationToken = default);

    Task<PullRequestThreadStatusChange> SetThreadStatusAsync(
        int prId,
        string repo,
        int threadId,
        string status,
        CancellationToken cancellationToken = default);

    Task<PullRequestReviewer> SetVoteAsync(
        int prId,
        string repo,
        string reviewerId,
        PullRequestVoteChange change,
        CancellationToken cancellationToken = default);
}
