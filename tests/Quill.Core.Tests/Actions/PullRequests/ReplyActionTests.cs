using Quill.Core.Actions.PullRequests;
using Quill.Core.Models;
using Quill.Tests.Shared.Fakes;
using Shouldly;

namespace Quill.Core.Tests.Actions.PullRequests;

public class ReplyActionTests
{
    [Fact]
    public async Task RunAsync_ReadsThePullRequestThenReplies()
    {
        string? sent = null;
        var prs = Scripted(text => sent = text);

        await ReplyAction.RunAsync(prs, new PrReplyRequest(42, 7, "Done in 1a2b3c4.\n"), TestContext.Current.CancellationToken);

        prs.Calls.ShouldBe(["GetById(42)", "Reply(42,importer,7)"]);
        sent.ShouldBe("Done in 1a2b3c4.\n");
    }

    [Fact]
    public async Task RunAsync_ReturnsTheCommentRow()
    {
        var prs = Scripted(_ => { });

        var row = await ReplyAction.RunAsync(prs, new PrReplyRequest(42, 7, "Done in 1a2b3c4.\n"), TestContext.Current.CancellationToken);

        row.Id.ShouldBe(2);
        row.Author.ShouldBe("Jane Doe");
        row.Text.ShouldBe("Done in 1a2b3c4.\n");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\n\t \r\n")]
    public async Task RunAsync_EmptyText_ThrowsUsageAndSendsNothing(string text)
    {
        var prs = Scripted(_ => { });

        var exception = await Should.ThrowAsync<UsageException>(
            () => ReplyAction.RunAsync(prs, new PrReplyRequest(42, 7, text), TestContext.Current.CancellationToken));

        exception.Message.ShouldBe("The reply text is empty.");
        prs.Calls.ShouldBeEmpty();
    }

    private static ScriptedPullRequestClient Scripted(Action<string> onReply) => new()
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
        Reply = (_, _, _, content) =>
        {
            onReply(content);
            return new PullRequestComment
            {
                Id = 2,
                Author = "Jane Doe",
                CreatedDate = new DateTimeOffset(2026, 11, 28, 16, 0, 0, TimeSpan.Zero),
                LastUpdatedDate = new DateTimeOffset(2026, 11, 28, 16, 0, 0, TimeSpan.Zero),
                UsersLiked = [],
                Content = content,
            };
        },
    };
}
