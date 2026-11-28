using Quill.Core.Models;

namespace Quill.Core.Actions.PullRequests;

public static class VoteAction
{
    public static async Task<PullRequestVoteResult> RunAsync(
        IAzureDevOpsPullRequestClient pullRequests,
        IdentityResolver people,
        PrVoteRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pullRequests);
        ArgumentNullException.ThrowIfNull(people);
        ArgumentNullException.ThrowIfNull(request);

        var vote = PullRequestVotes.Number(request.Vote);
        var me = await people.MeAsync();
        var pullRequest = await pullRequests.GetByIdAsync(request.Id, cancellationToken);

        var keepRequired = pullRequest.Reviewers.Any(
            r => r.IsRequired && string.Equals(r.Id, me.Id, StringComparison.OrdinalIgnoreCase));

        var answer = await pullRequests.SetVoteAsync(
            request.Id,
            pullRequest.RepoName,
            me.Id,
            new PullRequestVoteChange(vote, vote > 0, keepRequired),
            cancellationToken);

        if (answer.Vote != vote)
        {
            throw new RejectedException($"The server answered 200 and left the vote at {PullRequestVotes.Name(answer.Vote)}.");
        }

        return new PullRequestVoteResult
        {
            Id = request.Id,
            MyVote = PullRequestVotes.Name(answer.Vote),
            MyIsRequired = answer.IsRequired,
        };
    }
}
