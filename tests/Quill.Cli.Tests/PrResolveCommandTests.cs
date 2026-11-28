using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Quill.Core;
using Quill.Core.Models;
using Quill.Tests.Shared.Fakes;
using Shouldly;

namespace Quill.Cli.Tests;

[Collection(nameof(ProcessStateCollection))]
public sealed class PrResolveCommandTests : IDisposable
{
#pragma warning disable CA2213 // The process owns the original console streams; this class only puts them back
    private readonly TextWriter _originalOut = Console.Out;
    private readonly TextWriter _originalError = Console.Error;
#pragma warning restore CA2213
    private readonly StringWriter _output = new();

    public PrResolveCommandTests()
    {
        Console.SetOut(_output);
        Console.SetError(_output);
    }

    public void Dispose()
    {
        Console.SetOut(_originalOut);
        Console.SetError(_originalError);
        Environment.ExitCode = 0;
        _output.Dispose();
    }

    [Fact]
    public async Task InvokeAsync_Status_SetsItAndPrintsOneRow()
    {
        var fake = Scripted("fixed");
        await using var services = Services(fake);

        var exitCode = await CliHost.InvokeAsync(["pr", "resolve", "42", "7", "--status", "fixed"], services);

        exitCode.ShouldBe(0);
        fake.Calls.ShouldBe(["GetById(42)", "SetThreadStatus(42,importer,7,fixed)"]);
        using var row = JsonDocument.Parse(_output.ToString());
        row.RootElement.ValueKind.ShouldBe(JsonValueKind.Object);
        row.RootElement.EnumerateObject().Select(p => p.Name).ShouldBe(["id", "status", "lastUpdatedDate"]);
        row.RootElement.GetProperty("id").GetInt32().ShouldBe(7);
        row.RootElement.GetProperty("status").GetString().ShouldBe("fixed");
        row.RootElement.GetProperty("lastUpdatedDate").GetString().ShouldBe("2026-11-23T16:00:00Z");
    }

    [Fact]
    public async Task InvokeAsync_PrintsTheStatusOfTheAnswer()
    {
        var fake = Scripted(string.Empty);
        await using var services = Services(fake);

        var exitCode = await CliHost.InvokeAsync(["pr", "resolve", "42", "7", "--status", "fixed"], services);

        exitCode.ShouldBe(0);
        using var row = JsonDocument.Parse(_output.ToString());
        row.RootElement.GetProperty("status").GetString().ShouldBe(string.Empty);
    }

    [Theory]
    [InlineData("--status", "unknown")]
    [InlineData("--status", "Fixed")]
    [InlineData]
    public async Task InvokeAsync_UnknownOrMissingStatus_ExitsUsageAndSendsNothing(params string[] statusArgs)
    {
        var fake = Scripted("fixed");
        await using var services = Services(fake);

        var exitCode = await CliHost.InvokeAsync(["pr", "resolve", "42", "7", .. statusArgs], services);

        exitCode.ShouldBe(3);
        _output.ToString().ShouldContain("active, fixed, wontFix, closed, byDesign, pending");
        fake.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task InvokeAsync_UnknownThread_PrintsTheMessageAndExits1()
    {
        const string message = "The server found no review thread with ID 99.";
        var fake = Scripted("fixed");
        fake.SetThreadStatus = (_, _, _, _) => throw new RejectedException(message);
        await using var services = Services(fake);

        var exitCode = await CliHost.InvokeAsync(["pr", "resolve", "42", "99", "--status", "fixed"], services);

        exitCode.ShouldBe(1);
        _output.ToString().ShouldContain(message);
    }

    private static ServiceProvider Services(ScriptedPullRequestClient fake) =>
        new ServiceCollection().AddSingleton<IAzureDevOpsPullRequestClient>(fake).BuildServiceProvider();

    private static ScriptedPullRequestClient Scripted(string storedStatus) => new()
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
        SetThreadStatus = (_, _, threadId, _) => new PullRequestThreadStatusChange(
            threadId,
            storedStatus,
            new DateTimeOffset(2026, 11, 23, 16, 0, 0, TimeSpan.Zero)),
    };
}
