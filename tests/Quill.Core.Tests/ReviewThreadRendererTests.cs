using Quill.Core.Models;
using Shouldly;

namespace Quill.Core.Tests;

public class ReviewThreadRendererTests
{
    [Theory]
    [InlineData("Use `List<int>` here, or Dictionary<string, T>.")]
    [InlineData("```suggestion\nvar items = new List<int>();\n```")]
    [InlineData("Trailing spaces and a newline.  \n")]
    [InlineData("<details><summary>Log</summary>\n\ntext\n\n</details>")]
    [InlineData("See https://devops.example.com/COL/PROJ/_workitems/edit/42")]
    [InlineData("first\r\nsecond")]
    [InlineData("")]
    public void Render_KeepsTheCommentBodyAsTheServerSentIt(string content)
    {
        var rows = ReviewThreadRenderer.Render([Thread(1, content)]);

        rows.Single().Comments.Single().Text.ShouldBe(content);
    }

    [Fact]
    public void Render_KeepsThreadOrder()
    {
        var rows = ReviewThreadRenderer.Render([Thread(1, "first"), Thread(2, "second")]);

        rows.Select(r => r.Id).ShouldBe([1, 2]);
    }

    private static PullRequestThread Thread(int id, string content) => new()
    {
        Id = id,
        Status = "active",
        PublishedDate = new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.Zero),
        LastUpdatedDate = new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.Zero),
        Comments =
        [
            new PullRequestComment
            {
                Id = 1,
                Author = "Jane Doe",
                CreatedDate = new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.Zero),
                LastUpdatedDate = new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.Zero),
                UsersLiked = [],
                Content = content,
            },
        ],
    };
}
