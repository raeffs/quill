using System.Net;
using System.Text.Json;
using Quill.Core;
using Quill.Core.Models;
using Quill.Tests.Shared;
using Shouldly;

namespace Quill.AzureDevOps.Tests;

public class AzureDevOpsPullRequestClientEditTests
{
    private const string AnswerJson = """
    {
        "pullRequestId": 42,
        "codeReviewId": 42,
        "title": "Cache resolved identities",
        "description": "Why.\r\n",
        "status": "active",
        "isDraft": true,
        "mergeStatus": "succeeded",
        "sourceRefName": "refs/heads/feature/cache",
        "targetRefName": "refs/heads/main",
        "creationDate": "2026-11-23T15:00:00Z",
        "createdBy": {"displayName": "Jane Doe"},
        "repository": {"name": "importer"},
        "reviewers": [{"id": "reviewer-1", "displayName": "Jane Doe", "vote": 0}]
    }
    """;

    private const string AnswerWithoutDescriptionJson = """
    {
        "pullRequestId": 42,
        "title": "Cache resolved identities",
        "status": "active",
        "isDraft": true,
        "sourceRefName": "refs/heads/feature/cache",
        "targetRefName": "refs/heads/main",
        "creationDate": "2026-11-23T15:00:00Z",
        "createdBy": {"displayName": "Jane Doe"},
        "repository": {"name": "importer"},
        "reviewers": []
    }
    """;

    [Fact]
    public async Task EditAsync_PatchesThePullRequest()
    {
        using var handler = new FakeHttpHandler(AnswerJson, HttpStatusCode.OK);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        await client.EditAsync(42, "importer", new PullRequestEdit("New title", null), TestContext.Current.CancellationToken);

        handler.LastRequest!.Method.ShouldBe(HttpMethod.Patch);
        handler.LastRequest.RequestUri!.ToString().ShouldStartWith(
            $"{TestConstants.ServerUrl}/{TestConstants.Collection}/{TestConstants.Project}/_apis/git/repositories/importer/pullRequests/42?");
        handler.LastRequest.Content!.Headers.ContentType!.MediaType.ShouldBe("application/json");
        handler.RequestCount.ShouldBe(1);
    }

    [Fact]
    public async Task EditAsync_TitleAlone_SendsTheTitleAlone()
    {
        using var handler = new FakeHttpHandler(AnswerJson, HttpStatusCode.OK);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        await client.EditAsync(42, "importer", new PullRequestEdit("  New title  ", null), TestContext.Current.CancellationToken);

        using var body = JsonDocument.Parse(handler.LastRequestBody!);
        var root = body.RootElement;
        root.GetProperty("title").GetString().ShouldBe("  New title  ");
        root.EnumerateObject().Count().ShouldBe(1);
    }

    [Fact]
    public async Task EditAsync_DescriptionAlone_SendsTheDescriptionAlone()
    {
        using var handler = new FakeHttpHandler(AnswerJson, HttpStatusCode.OK);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        await client.EditAsync(42, "importer", new PullRequestEdit(null, "  one\r\ntwo\n\n"), TestContext.Current.CancellationToken);

        using var body = JsonDocument.Parse(handler.LastRequestBody!);
        var root = body.RootElement;
        root.GetProperty("description").GetString().ShouldBe("  one\r\ntwo\n\n");
        root.EnumerateObject().Count().ShouldBe(1);
    }

    [Fact]
    public async Task EditAsync_Both_SendsBothInOneRequest()
    {
        using var handler = new FakeHttpHandler(AnswerJson, HttpStatusCode.OK);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        await client.EditAsync(42, "importer", new PullRequestEdit("New title", "Why."), TestContext.Current.CancellationToken);

        using var body = JsonDocument.Parse(handler.LastRequestBody!);
        body.RootElement.EnumerateObject().Select(p => p.Name).ShouldBe(["title", "description"], ignoreOrder: true);
        handler.RequestCount.ShouldBe(1);
    }

    [Fact]
    public async Task EditAsync_EmptyDescription_SendsAnEmptyString()
    {
        using var handler = new FakeHttpHandler(AnswerWithoutDescriptionJson, HttpStatusCode.OK);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        await client.EditAsync(42, "importer", new PullRequestEdit(null, string.Empty), TestContext.Current.CancellationToken);

        using var body = JsonDocument.Parse(handler.LastRequestBody!);
        var description = body.RootElement.GetProperty("description");
        description.ValueKind.ShouldBe(JsonValueKind.String);
        description.GetString().ShouldBe(string.Empty);
    }

    [Fact]
    public async Task EditAsync_MapsTheServerAnswer()
    {
        using var handler = new FakeHttpHandler(AnswerJson, HttpStatusCode.OK);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        var edited = await client.EditAsync(42, "importer", new PullRequestEdit("Sent title", "Sent."), TestContext.Current.CancellationToken);

        edited.Title.ShouldBe("Cache resolved identities");
        edited.Description.ShouldBe("Why.\r\n");
        edited.RepoName.ShouldBe("importer");
        edited.Reviewers.Select(r => r.DisplayName).ShouldBe(["Jane Doe"]);
    }

    [Fact]
    public async Task EditAsync_AnswerWithoutDescription_GivesAnEmptyDescription()
    {
        using var handler = new FakeHttpHandler(AnswerWithoutDescriptionJson, HttpStatusCode.OK);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        var edited = await client.EditAsync(42, "importer", new PullRequestEdit(null, string.Empty), TestContext.Current.CancellationToken);

        edited.Description.ShouldBe(string.Empty);
    }

    [Fact]
    public async Task EditAsync_NothingToEdit_Throws()
    {
        using var handler = new FakeHttpHandler(AnswerJson, HttpStatusCode.OK);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        await Should.ThrowAsync<ArgumentException>(
            () => client.EditAsync(42, "importer", new PullRequestEdit(null, null), TestContext.Current.CancellationToken));

        handler.RequestCount.ShouldBe(0);
    }

    [Fact]
    public async Task EditAsync_NotEditable400_ThrowsRejected()
    {
        using var handler = new FakeHttpHandler(
            """{"message":"TF401181: The pull request cannot be edited due to its state.","typeKey":"GitPullRequestNotEditableException"}""",
            HttpStatusCode.BadRequest);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        var exception = await Should.ThrowAsync<RejectedException>(
            () => client.EditAsync(42, "importer", new PullRequestEdit("New title", null), TestContext.Current.CancellationToken));

        exception.Message.ShouldContain("TF401181");
    }

    [Fact]
    public async Task EditAsync_DescriptionTooLong400_ThrowsRejected()
    {
        using var handler = new FakeHttpHandler(
            """{"message":"Invalid argument value.\r\nParameter name: A description for a pull request must not be longer than 4000 characters.","typeKey":"InvalidArgumentValueException"}""",
            HttpStatusCode.BadRequest);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        var exception = await Should.ThrowAsync<RejectedException>(
            () => client.EditAsync(42, "importer", new PullRequestEdit(null, "Why."), TestContext.Current.CancellationToken));

        exception.Message.ShouldContain("4000 characters");
    }

    [Fact]
    public async Task EditAsync_Unauthorized_ThrowsDenied()
    {
        using var handler = new FakeHttpHandler(string.Empty, HttpStatusCode.Unauthorized);
        using var httpClient = TestHttp.Client(handler);
        var client = new AzureDevOpsPullRequestClient(TestHttp.Server(httpClient));

        await Should.ThrowAsync<DeniedException>(
            () => client.EditAsync(42, "importer", new PullRequestEdit("New title", null), TestContext.Current.CancellationToken));
    }
}
