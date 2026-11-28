using System.Net;
using System.Text.Json;
using Quill.Core;
using Quill.Core.Models;
using Quill.Tests.Shared;
using Shouldly;

namespace Quill.AzureDevOps.Tests;

public class AzureDevOpsPullRequestClientSetVoteTests
{
    private const string ReviewerJson = """
    {
        "reviewerUrl": "https://dev.example.com/Contoso/_apis/git/repositories/importer/pullRequests/42/reviewers/user-1",
        "vote": -5,
        "hasDeclined": false,
        "isFlagged": false,
        "displayName": "Jane Doe",
        "id": "user-1",
        "uniqueName": "CONTOSO\\jane"
    }
    """;

    private const string RequiredReviewerJson = """
    {
        "reviewerUrl": "https://dev.example.com/Contoso/_apis/git/repositories/importer/pullRequests/42/reviewers/user-1",
        "vote": 10,
        "hasDeclined": false,
        "isFlagged": false,
        "isRequired": true,
        "displayName": "Jane Doe",
        "id": "user-1",
        "uniqueName": "CONTOSO\\jane"
    }
    """;

    [Fact]
    public async Task SetVoteAsync_PutsTheReviewer()
    {
        using var handler = new FakeHttpHandler(ReviewerJson, HttpStatusCode.OK);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        await client.SetVoteAsync(42, "importer", "user-1", new PullRequestVoteChange(-5, false, false), TestContext.Current.CancellationToken);

        handler.LastRequest!.Method.ShouldBe(HttpMethod.Put);
        handler.LastRequest.RequestUri!.ToString().ShouldStartWith(
            $"{TestConstants.ServerUrl}/{TestConstants.Collection}/{TestConstants.Project}/_apis/git/repositories/importer/pullRequests/42/reviewers/user-1?");
        handler.LastRequest.Content!.Headers.ContentType!.MediaType.ShouldBe("application/json");
        handler.RequestCount.ShouldBe(1);
    }

    [Theory]
    [InlineData(-5)]
    [InlineData(-10)]
    [InlineData(0)]
    public async Task SetVoteAsync_SendsTheVoteAlone(int vote)
    {
        using var body = await SentBodyAsync(new PullRequestVoteChange(vote, false, false));

        body.RootElement.GetProperty("vote").GetInt32().ShouldBe(vote);
        body.RootElement.EnumerateObject().Select(p => p.Name).ShouldBe(["vote"]);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(5)]
    public async Task SetVoteAsync_Reapprove_SendsTheKey(int vote)
    {
        using var body = await SentBodyAsync(new PullRequestVoteChange(vote, true, false));

        body.RootElement.EnumerateObject().Select(p => p.Name).ShouldBe(["vote", "isReapprove"], ignoreOrder: true);
        body.RootElement.GetProperty("vote").GetInt32().ShouldBe(vote);
        body.RootElement.GetProperty("isReapprove").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task SetVoteAsync_KeepRequired_SendsIsRequired()
    {
        using var body = await SentBodyAsync(new PullRequestVoteChange(-5, false, true));

        body.RootElement.EnumerateObject().Select(p => p.Name).ShouldBe(["vote", "isRequired"], ignoreOrder: true);
        body.RootElement.GetProperty("isRequired").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task SetVoteAsync_ReapproveAndKeepRequired_SendsBoth()
    {
        using var body = await SentBodyAsync(new PullRequestVoteChange(10, true, true));

        body.RootElement.EnumerateObject().Select(p => p.Name).ShouldBe(["vote", "isReapprove", "isRequired"], ignoreOrder: true);
    }

    [Fact]
    public async Task SetVoteAsync_MapsTheServerAnswer()
    {
        using var handler = new FakeHttpHandler(RequiredReviewerJson, HttpStatusCode.OK);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        var reviewer = await client.SetVoteAsync(42, "importer", "user-1", new PullRequestVoteChange(10, true, true), TestContext.Current.CancellationToken);

        reviewer.Id.ShouldBe("user-1");
        reviewer.DisplayName.ShouldBe("Jane Doe");
        reviewer.Vote.ShouldBe(10);
        reviewer.IsRequired.ShouldBeTrue();
    }

    [Fact]
    public async Task SetVoteAsync_AnswerWithoutIsRequired_GivesFalse()
    {
        using var handler = new FakeHttpHandler(ReviewerJson, HttpStatusCode.OK);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        var reviewer = await client.SetVoteAsync(42, "importer", "user-1", new PullRequestVoteChange(-5, false, false), TestContext.Current.CancellationToken);

        reviewer.IsRequired.ShouldBeFalse();
        reviewer.Vote.ShouldBe(-5);
    }

    [Fact]
    public async Task SetVoteAsync_AnswerVoteDiffers_ReturnsTheAnswer()
    {
        using var handler = new FakeHttpHandler(ReviewerJson, HttpStatusCode.OK);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        var reviewer = await client.SetVoteAsync(42, "importer", "user-1", new PullRequestVoteChange(10, true, false), TestContext.Current.CancellationToken);

        reviewer.Vote.ShouldBe(-5);
    }

    [Fact]
    public async Task SetVoteAsync_Draft400_ThrowsRejected()
    {
        using var handler = new FakeHttpHandler(
            """{"message":"You cannot vote on draft pull requests.","typeKey":"GitPullRequestDraftCannotVoteException"}""",
            HttpStatusCode.BadRequest);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        var exception = await Should.ThrowAsync<RejectedException>(
            () => client.SetVoteAsync(42, "importer", "user-1", new PullRequestVoteChange(10, true, false), TestContext.Current.CancellationToken));

        exception.Message.ShouldContain("draft");
    }

    [Fact]
    public async Task SetVoteAsync_NotEditable400_ThrowsRejected()
    {
        using var handler = new FakeHttpHandler(
            """{"message":"TF401181: The pull request cannot be edited due to its state.","typeKey":"GitPullRequestNotEditableException"}""",
            HttpStatusCode.BadRequest);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        var exception = await Should.ThrowAsync<RejectedException>(
            () => client.SetVoteAsync(42, "importer", "user-1", new PullRequestVoteChange(-5, false, false), TestContext.Current.CancellationToken));

        exception.Message.ShouldContain("TF401181");
    }

    [Fact]
    public async Task SetVoteAsync_Unauthorized_ThrowsDenied()
    {
        using var handler = new FakeHttpHandler(string.Empty, HttpStatusCode.Unauthorized);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        await Should.ThrowAsync<DeniedException>(
            () => client.SetVoteAsync(42, "importer", "user-1", new PullRequestVoteChange(-5, false, false), TestContext.Current.CancellationToken));
    }

    private static async Task<JsonDocument> SentBodyAsync(PullRequestVoteChange change)
    {
        using var handler = new FakeHttpHandler(ReviewerJson, HttpStatusCode.OK);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        await client.SetVoteAsync(42, "importer", "user-1", change, TestContext.Current.CancellationToken);

        return JsonDocument.Parse(handler.LastRequestBody!);
    }
}
