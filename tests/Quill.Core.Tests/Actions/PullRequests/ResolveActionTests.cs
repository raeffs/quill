using Quill.Core.Actions.PullRequests;
using Quill.Core.Models;
using Quill.Tests.Shared.Fakes;
using Shouldly;

namespace Quill.Core.Tests.Actions.PullRequests;

public class ResolveActionTests
{
    [Fact]
    public async Task RunAsync_ReadsThePullRequestThenSetsTheStatus()
    {
        var prs = Scripted();

        await ResolveAction.RunAsync(prs, new PrResolveRequest(42, 7, "fixed"), TestContext.Current.CancellationToken);

        prs.Calls.ShouldBe(["GetById(42)", "SetThreadStatus(42,importer,7,fixed)"]);
    }

    [Fact]
    public async Task RunAsync_ReturnsTheStatusTheServerStored()
    {
        var prs = Scripted();

        var row = await ResolveAction.RunAsync(prs, new PrResolveRequest(42, 7, "fixed"), TestContext.Current.CancellationToken);

        row.Id.ShouldBe(7);
        row.Status.ShouldBe("wontFix");
        row.LastUpdatedDate.ShouldBe("2026-11-23T16:00:00Z");
    }

    [Fact]
    public async Task RunAsync_Active_ReopensWithTheSameCall()
    {
        var prs = Scripted();

        await ResolveAction.RunAsync(prs, new PrResolveRequest(42, 7, "active"), TestContext.Current.CancellationToken);

        prs.Calls[^1].ShouldBe("SetThreadStatus(42,importer,7,active)");
    }

    private static ScriptedPullRequestClient Scripted() => new()
    {
        GetById = id => new PullRequest
        {
            Id = id,
            Title = "Add the importer",
            AuthorDisplayName = "Jane Doe",
            Status = "active",
            IsDraft = false,
            RepoName = "importer",
            SourceBranch = "feature/importer",
            TargetBranch = "main",
            CreatedDate = new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.Zero),
            Reviewers = [],
            WebUrl = "https://dev.example.com/Contoso/_git/importer/pullrequest/42",
            ProjectId = "proj",
            CodeReviewId = 99,
            Description = string.Empty,
        },
        SetThreadStatus = (_, _, _, _) => new PullRequestThreadStatusChange(
            7,
            "wontFix",
            new DateTimeOffset(2026, 11, 23, 16, 0, 0, 797, TimeSpan.Zero)),
    };
}
