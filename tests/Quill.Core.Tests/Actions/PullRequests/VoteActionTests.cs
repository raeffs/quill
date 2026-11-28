using Quill.Core.Actions.PullRequests;
using Quill.Core.Models;
using Quill.Tests.Shared.Fakes;
using Shouldly;

namespace Quill.Core.Tests.Actions.PullRequests;

public class VoteActionTests
{
    private PullRequestVoteChange? _sent;

    [Fact]
    public async Task RunAsync_ReadsTheUserThenThePullRequestThenVotes()
    {
        var prs = Scripted();
        var identity = new ScriptedIdentityClient();

        await VoteAction.RunAsync(prs, People(identity), new PrVoteRequest(42, "waitingForAuthor"), TestContext.Current.CancellationToken);

        identity.Calls.ShouldBe(["GetCurrentUser"]);
        prs.Calls.ShouldBe(["GetById(42)", "SetVote(42,importer,user-1)"]);
    }

    [Theory]
    [InlineData("approved", 10)]
    [InlineData("approvedWithSuggestions", 5)]
    [InlineData("waitingForAuthor", -5)]
    [InlineData("rejected", -10)]
    [InlineData("noVote", 0)]
    public async Task RunAsync_SendsTheNumberOfTheVote(string vote, int number)
    {
        await VoteAction.RunAsync(Scripted(), People(), new PrVoteRequest(42, vote), TestContext.Current.CancellationToken);

        _sent!.Vote.ShouldBe(number);
    }

    [Theory]
    [InlineData("approved", true)]
    [InlineData("approvedWithSuggestions", true)]
    [InlineData("waitingForAuthor", false)]
    [InlineData("rejected", false)]
    [InlineData("noVote", false)]
    public async Task RunAsync_ApprovingVote_Reapproves(string vote, bool reapprove)
    {
        await VoteAction.RunAsync(Scripted(), People(), new PrVoteRequest(42, vote), TestContext.Current.CancellationToken);

        _sent!.IsReapprove.ShouldBe(reapprove);
    }

    [Fact]
    public async Task RunAsync_RequiredReviewer_KeepsRequired()
    {
        var prs = Scripted(reviewers: [Reviewer("user-1", 0, true)]);

        var row = await VoteAction.RunAsync(prs, People(), new PrVoteRequest(42, "waitingForAuthor"), TestContext.Current.CancellationToken);

        _sent!.KeepRequired.ShouldBeTrue();
        row.MyIsRequired.ShouldBeTrue();
    }

    [Fact]
    public async Task RunAsync_RequiredReviewerIdInOtherCase_KeepsRequired()
    {
        var prs = Scripted(reviewers: [Reviewer("USER-1", 0, true)]);

        await VoteAction.RunAsync(prs, People(), new PrVoteRequest(42, "waitingForAuthor"), TestContext.Current.CancellationToken);

        _sent!.KeepRequired.ShouldBeTrue();
    }

    [Fact]
    public async Task RunAsync_OptionalReviewer_DoesNotKeepRequired()
    {
        var prs = Scripted(reviewers: [Reviewer("user-1", 0, false)]);

        await VoteAction.RunAsync(prs, People(), new PrVoteRequest(42, "waitingForAuthor"), TestContext.Current.CancellationToken);

        _sent!.KeepRequired.ShouldBeFalse();
    }

    [Fact]
    public async Task RunAsync_NotAReviewer_DoesNotKeepRequired()
    {
        var prs = Scripted(reviewers: [Reviewer("user-2", 0, true)]);

        await VoteAction.RunAsync(prs, People(), new PrVoteRequest(42, "waitingForAuthor"), TestContext.Current.CancellationToken);

        _sent!.KeepRequired.ShouldBeFalse();
    }

    [Fact]
    public async Task RunAsync_ReturnsTheRowOfTheAnswer()
    {
        var prs = Scripted();
        prs.SetVote = (_, _, id, _) => Reviewer(id, -5, true);

        var row = await VoteAction.RunAsync(prs, People(), new PrVoteRequest(42, "waitingForAuthor"), TestContext.Current.CancellationToken);

        row.Id.ShouldBe(42);
        row.MyVote.ShouldBe("waitingForAuthor");
        row.MyIsRequired.ShouldBeTrue();
    }

    [Theory]
    [InlineData("active", true)]
    [InlineData("abandoned", false)]
    [InlineData("completed", false)]
    public async Task RunAsync_DraftOrClosed_SendsTheVote(string status, bool isDraft)
    {
        var prs = Scripted(status: status, isDraft: isDraft);

        await VoteAction.RunAsync(prs, People(), new PrVoteRequest(42, "approved"), TestContext.Current.CancellationToken);

        prs.Calls[^1].ShouldBe("SetVote(42,importer,user-1)");
    }

    [Fact]
    public async Task RunAsync_AnswerShowsAnotherVote_ThrowsRejected()
    {
        var prs = Scripted();
        prs.SetVote = (_, _, id, _) => Reviewer(id, -5, false);

        var exception = await Should.ThrowAsync<RejectedException>(
            () => VoteAction.RunAsync(prs, People(), new PrVoteRequest(42, "approved"), TestContext.Current.CancellationToken));

        exception.Message.ShouldBe("The server answered 200 and left the vote at waitingForAuthor.");
    }

    [Fact]
    public async Task RunAsync_VoteAlreadyStood_Succeeds()
    {
        var prs = Scripted(reviewers: [Reviewer("user-1", 10, false)]);

        var row = await VoteAction.RunAsync(prs, People(), new PrVoteRequest(42, "approved"), TestContext.Current.CancellationToken);

        row.MyVote.ShouldBe("approved");
        prs.Calls.Count(call => call.StartsWith("SetVote", StringComparison.Ordinal)).ShouldBe(1);
    }

    private static IdentityResolver People(ScriptedIdentityClient? identity = null) =>
        new(identity ?? new ScriptedIdentityClient(), TestPersonCache.Create());

    private static PullRequestReviewer Reviewer(string id, int vote, bool isRequired) => new()
    {
        Id = id,
        DisplayName = "Jane Doe",
        Vote = vote,
        IsRequired = isRequired,
    };

    private ScriptedPullRequestClient Scripted(
        IReadOnlyList<PullRequestReviewer>? reviewers = null,
        string status = "active",
        bool isDraft = false) => new()
        {
            GetById = id => new PullRequest
            {
                Id = id,
                Title = "Add the importer",
                AuthorDisplayName = "Jane Doe",
                Status = status,
                IsDraft = isDraft,
                RepoName = "importer",
                SourceBranch = "feature/importer",
                TargetBranch = "main",
                CreatedDate = new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.Zero),
                Reviewers = reviewers ?? [],
                WebUrl = "https://dev.example.com/Contoso/_git/importer/pullrequest/42",
                ProjectId = "proj",
                CodeReviewId = 99,
                Description = string.Empty,
            },
            SetVote = (_, _, id, change) =>
            {
                _sent = change;
                return Reviewer(id, change.Vote, change.KeepRequired);
            },
        };
}
