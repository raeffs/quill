using System.Net;
using System.Text.Json;
using Quill.Core;
using Quill.Tests.Shared;
using Shouldly;

namespace Quill.AzureDevOps.Tests;

public class AzureDevOpsPullRequestClientReplyTests
{
    private const string ReplyJson = """
    {
        "id": 2,
        "parentCommentId": 1,
        "author": {"displayName": "Jane Doe"},
        "content": "Done in 1a2b3c4.\n",
        "publishedDate": "2026-11-28T16:01:50.88Z",
        "lastUpdatedDate": "2026-11-28T16:01:50.88Z",
        "lastContentUpdatedDate": "2026-11-28T16:01:50.88Z",
        "commentType": "text"
    }
    """;

    private const string UnknownThreadJson = """
    {"$id":"1","innerException":null,"message":"The comment thread with ID '99' does not exist, or you do not have permission to access it.","typeName":"Microsoft.VisualStudio.Services.CodeReview.Server.CommentThreadNotFoundException, Microsoft.VisualStudio.Services.CodeReview.Server","typeKey":"CommentThreadNotFoundException","errorCode":0,"eventId":3000}
    """;

    private static readonly DateTimeOffset Published = new(2026, 11, 28, 16, 1, 50, 880, TimeSpan.Zero);

    [Fact]
    public async Task ReplyAsync_PostsToTheCommentsEndpointOfTheThread()
    {
        using var handler = new FakeHttpHandler(ReplyJson, HttpStatusCode.OK);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        await client.ReplyAsync(42, "importer", 7, "Done.", TestContext.Current.CancellationToken);

        handler.LastRequest!.Method.ShouldBe(HttpMethod.Post);
        handler.LastRequest.RequestUri!.ToString().ShouldStartWith(
            $"{TestConstants.ServerUrl}/{TestConstants.Collection}/{TestConstants.Project}/_apis/git/repositories/importer/pullRequests/42/threads/7/comments?");
        handler.RequestCount.ShouldBe(1);
    }

    [Theory]
    [InlineData("Done in 1a2b3c4.\n")]
    [InlineData("  Use `List<int>`, a < b.  \r\n")]
    [InlineData("Fixes #123")]
    public async Task ReplyAsync_SendsTheTextVerbatimWithParentAndType(string content)
    {
        using var handler = new FakeHttpHandler(ReplyJson, HttpStatusCode.OK);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        await client.ReplyAsync(42, "importer", 7, content, TestContext.Current.CancellationToken);

        using var body = JsonDocument.Parse(handler.LastRequestBody!);
        var root = body.RootElement;
        root.GetProperty("content").GetString().ShouldBe(content);
        root.GetProperty("parentCommentId").GetInt32().ShouldBe(1);
        root.GetProperty("commentType").GetInt32().ShouldBe(1);
        root.EnumerateObject().Count().ShouldBe(3);
    }

    [Fact]
    public async Task ReplyAsync_MapsTheServerAnswer()
    {
        using var handler = new FakeHttpHandler(ReplyJson, HttpStatusCode.OK);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        var comment = await client.ReplyAsync(42, "importer", 7, "Done in 1a2b3c4.\n", TestContext.Current.CancellationToken);

        comment.Id.ShouldBe(2);
        comment.Author.ShouldBe("Jane Doe");
        comment.Content.ShouldBe("Done in 1a2b3c4.\n");
        comment.CreatedDate.ShouldBe(Published);
        comment.ModifiedDate.ShouldBeNull();
        comment.LastUpdatedDate.ShouldBe(Published);
        comment.UsersLiked.ShouldBeEmpty();
    }

    [Fact]
    public async Task ReplyAsync_AnswerWithoutContentOrAuthor_KeepsTheSentText()
    {
        using var handler = new FakeHttpHandler("""{"id":2,"publishedDate":"2026-11-28T16:01:50.88Z"}""", HttpStatusCode.OK);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        var comment = await client.ReplyAsync(42, "importer", 7, "Done.", TestContext.Current.CancellationToken);

        comment.Content.ShouldBe("Done.");
        comment.Author.ShouldBeNull();
        comment.UsersLiked.ShouldBeEmpty();
        comment.LastUpdatedDate.ShouldBe(comment.CreatedDate);
    }

    [Fact]
    public async Task ReplyAsync_UnknownThread500_ThrowsRejected()
    {
        using var handler = new FakeHttpHandler(UnknownThreadJson, HttpStatusCode.InternalServerError);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        var exception = await Should.ThrowAsync<RejectedException>(
            () => client.ReplyAsync(42, "importer", 99, "Done.", TestContext.Current.CancellationToken));

        exception.Message.ShouldBe(
            "The comment thread with ID '99' does not exist, or you do not have permission to access it. (500)");
    }

    [Fact]
    public async Task ReplyAsync_Other500_ThrowsUnavailable()
    {
        using var handler = new FakeHttpHandler(
            """{"message":"Boom","typeKey":"SomeOtherException"}""",
            HttpStatusCode.InternalServerError);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        await Should.ThrowAsync<UnavailableException>(
            () => client.ReplyAsync(42, "importer", 7, "Done.", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ReplyAsync_Unauthorized_ThrowsDenied()
    {
        using var handler = new FakeHttpHandler(string.Empty, HttpStatusCode.Unauthorized);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        await Should.ThrowAsync<DeniedException>(
            () => client.ReplyAsync(42, "importer", 7, "Done.", TestContext.Current.CancellationToken));
    }
}
