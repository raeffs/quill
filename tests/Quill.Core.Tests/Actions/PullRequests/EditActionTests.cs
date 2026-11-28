using Quill.Core.Actions.PullRequests;
using Quill.Core.Models;
using Quill.Tests.Shared.Fakes;
using Shouldly;

namespace Quill.Core.Tests.Actions.PullRequests;

public class EditActionTests
{
    private PullRequestEdit? _sent;

    [Fact]
    public async Task RunAsync_ReadsThePullRequestThenEdits()
    {
        var prs = Scripted();

        await EditAction.RunAsync(prs, new PrEditRequest(42, "New title", "Why."), TestContext.Current.CancellationToken);

        prs.Calls.ShouldBe(["GetById(42)", "Edit(42,importer)"]);
        _sent.ShouldBe(new PullRequestEdit("New title", "Why."));
    }

    [Fact]
    public async Task RunAsync_TitleAlone_LeavesTheDescriptionNull()
    {
        var prs = Scripted();

        await EditAction.RunAsync(prs, new PrEditRequest(42, "New title", null), TestContext.Current.CancellationToken);

        _sent.ShouldBe(new PullRequestEdit("New title", null));
    }

    [Fact]
    public async Task RunAsync_DescriptionGoesVerbatim()
    {
        var prs = Scripted();

        await EditAction.RunAsync(prs, new PrEditRequest(42, null, "  one\r\ntwo\n\n"), TestContext.Current.CancellationToken);

        _sent.ShouldBe(new PullRequestEdit(null, "  one\r\ntwo\n\n"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\n")]
    [InlineData(" \r\n\t")]
    public async Task RunAsync_BlankDescription_SendsAnEmptyString(string description)
    {
        var prs = Scripted();

        await EditAction.RunAsync(prs, new PrEditRequest(42, null, description), TestContext.Current.CancellationToken);

        _sent.ShouldNotBeNull();
        _sent.Description.ShouldBe(string.Empty);
        _sent.Title.ShouldBeNull();
    }

    [Fact]
    public async Task RunAsync_ReturnsTheRowOfTheAnswer()
    {
        var prs = Scripted();

        var row = await EditAction.RunAsync(prs, new PrEditRequest(42, "New title", "Why."), TestContext.Current.CancellationToken);

        row.Title.ShouldBe("Stored title");
        row.Description.ShouldBe("Stored.");
        row.Reviewers.Select(r => r.DisplayName).ShouldBe(["Jane Doe"]);
    }

    private static PullRequest PullRequestWith(int id, string title, string description, IReadOnlyList<PullRequestReviewer> reviewers) => new()
    {
        Id = id,
        Title = title,
        AuthorDisplayName = "Jane Doe",
        Status = "active",
        IsDraft = false,
        RepoName = "importer",
        SourceBranch = "feature/importer",
        TargetBranch = "main",
        CreatedDate = new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.Zero),
        Reviewers = reviewers,
        WebUrl = "https://dev.example.com/Contoso/_git/importer/pullrequest/42",
        ProjectId = "proj",
        CodeReviewId = 99,
        Description = description,
    };

    private ScriptedPullRequestClient Scripted() => new()
    {
        GetById = id => PullRequestWith(id, "Add the importer", string.Empty, []),
        Edit = (id, _, edit) =>
        {
            _sent = edit;
            return PullRequestWith(
                id,
                "Stored title",
                "Stored.",
                [new PullRequestReviewer { Id = "reviewer-1", DisplayName = "Jane Doe", Vote = 10, IsRequired = true }]);
        },
    };
}
