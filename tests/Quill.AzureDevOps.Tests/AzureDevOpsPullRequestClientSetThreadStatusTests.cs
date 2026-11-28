using System.Net;
using System.Text.Json;
using Quill.Core;
using Quill.Tests.Shared;
using Shouldly;

namespace Quill.AzureDevOps.Tests;

public class AzureDevOpsPullRequestClientSetThreadStatusTests
{
    private const string ThreadJson = """
    {
        "pullRequestThreadContext": {"iterationContext": {"firstComparingIteration": 1, "secondComparingIteration": 1}, "changeTrackingId": 1},
        "id": 7,
        "publishedDate": "2026-11-23T15:00:00.21Z",
        "lastUpdatedDate": "2026-11-23T16:00:00.797Z",
        "comments": [{"id": 1, "parentCommentId": 0, "author": {"displayName": "Jane Doe"}, "content": "Rename this.", "publishedDate": "2026-11-23T15:00:00.21Z", "commentType": "text"}],
        "status": "wontFix",
        "threadContext": {"filePath": "/src/Importer.cs", "rightFileStart": {"line": 1, "offset": 1}, "rightFileEnd": {"line": 1, "offset": 5}},
        "isDeleted": false
    }
    """;

    public static TheoryData<string> KnownStatuses => [.. ThreadStatus.All];

    [Fact]
    public async Task SetThreadStatusAsync_PatchesTheThread()
    {
        using var handler = new FakeHttpHandler(ThreadJson, HttpStatusCode.OK);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        await client.SetThreadStatusAsync(42, "importer", 7, "fixed", TestContext.Current.CancellationToken);

        handler.LastRequest!.Method.ShouldBe(HttpMethod.Patch);
        handler.LastRequest.RequestUri!.ToString().ShouldStartWith(
            $"{TestConstants.ServerUrl}/{TestConstants.Collection}/{TestConstants.Project}/_apis/git/repositories/importer/pullRequests/42/threads/7?");
        handler.LastRequest.Content!.Headers.ContentType!.MediaType.ShouldBe("application/json");
        handler.RequestCount.ShouldBe(1);
    }

    [Theory]
    [MemberData(nameof(KnownStatuses))]
    public async Task SetThreadStatusAsync_SendsTheStatusAlone(string status)
    {
        using var handler = new FakeHttpHandler(ThreadJson, HttpStatusCode.OK);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        await client.SetThreadStatusAsync(42, "importer", 7, status, TestContext.Current.CancellationToken);

        using var body = JsonDocument.Parse(handler.LastRequestBody!);
        var root = body.RootElement;
        root.GetProperty("status").GetString().ShouldBe(status);
        root.EnumerateObject().Count().ShouldBe(1);
    }

    [Fact]
    public async Task SetThreadStatusAsync_MapsTheServerAnswer()
    {
        using var handler = new FakeHttpHandler(ThreadJson, HttpStatusCode.OK);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        var change = await client.SetThreadStatusAsync(42, "importer", 7, "fixed", TestContext.Current.CancellationToken);

        change.Id.ShouldBe(7);
        change.Status.ShouldBe("wontFix");
        change.LastUpdatedDate.ShouldBe(new DateTimeOffset(2026, 11, 23, 16, 0, 0, 797, TimeSpan.Zero));
    }

    [Fact]
    public async Task SetThreadStatusAsync_AnswerWithoutStatus_GivesAnEmptyStatus()
    {
        using var handler = new FakeHttpHandler(
            """{"id":7,"publishedDate":"2026-11-23T15:00:00Z","lastUpdatedDate":"2026-11-23T16:00:00Z"}""",
            HttpStatusCode.OK);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        var change = await client.SetThreadStatusAsync(42, "importer", 7, "fixed", TestContext.Current.CancellationToken);

        change.Status.ShouldBe(string.Empty);
    }

    [Fact]
    public async Task SetThreadStatusAsync_AnswerWithoutLastUpdatedDate_TakesThePublishedDate()
    {
        using var handler = new FakeHttpHandler(
            """{"id":7,"status":"fixed","publishedDate":"2026-11-23T15:00:00Z"}""",
            HttpStatusCode.OK);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        var change = await client.SetThreadStatusAsync(42, "importer", 7, "fixed", TestContext.Current.CancellationToken);

        change.LastUpdatedDate.ShouldBe(new DateTimeOffset(2026, 11, 23, 15, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task SetThreadStatusAsync_NullAnswer_ThrowsRejected()
    {
        using var handler = new FakeHttpHandler("null", HttpStatusCode.OK);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        var exception = await Should.ThrowAsync<RejectedException>(
            () => client.SetThreadStatusAsync(42, "importer", 99, "fixed", TestContext.Current.CancellationToken));

        exception.Message.ShouldBe("The server found no review thread with ID 99.");
    }

    [Fact]
    public async Task SetThreadStatusAsync_UnknownPullRequest404_ThrowsRejected()
    {
        using var handler = new FakeHttpHandler(
            """{"message":"TF401180: The requested pull request was not found.","typeKey":"GitPullRequestNotFoundException"}""",
            HttpStatusCode.NotFound);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        var exception = await Should.ThrowAsync<RejectedException>(
            () => client.SetThreadStatusAsync(42, "importer", 7, "fixed", TestContext.Current.CancellationToken));

        exception.Message.ShouldContain("TF401180");
    }

    [Fact]
    public async Task SetThreadStatusAsync_Unauthorized_ThrowsDenied()
    {
        using var handler = new FakeHttpHandler(string.Empty, HttpStatusCode.Unauthorized);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        await Should.ThrowAsync<DeniedException>(
            () => client.SetThreadStatusAsync(42, "importer", 7, "fixed", TestContext.Current.CancellationToken));
    }
}
