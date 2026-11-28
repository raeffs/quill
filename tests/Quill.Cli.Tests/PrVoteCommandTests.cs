using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Quill.Core;
using Quill.Core.Models;
using Quill.Tests.Shared.Fakes;
using Shouldly;

namespace Quill.Cli.Tests;

[Collection(nameof(ProcessStateCollection))]
public sealed class PrVoteCommandTests : IDisposable
{
    private const string Values = "approved, approvedWithSuggestions, waitingForAuthor, rejected, noVote";

#pragma warning disable CA2213 // The process owns the original console streams; this class only puts them back
    private readonly TextWriter _originalOut = Console.Out;
    private readonly TextWriter _originalError = Console.Error;
#pragma warning restore CA2213
    private readonly StringWriter _output = new();
    private readonly ScriptedIdentityClient _identity = new();
    private PullRequestVoteChange? _sent;

    public PrVoteCommandTests()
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
    public async Task InvokeAsync_Vote_SetsItAndPrintsOneRow()
    {
        var fake = Scripted();
        await using var services = Services(fake);

        var exitCode = await CliHost.InvokeAsync(["pr", "vote", "42", "--vote", "waitingForAuthor"], services);

        exitCode.ShouldBe(0);
        fake.Calls.ShouldBe(["GetById(42)", "SetVote(42,importer,user-1)"]);
        _sent.ShouldBe(new PullRequestVoteChange(-5, false, false));
        using var row = JsonDocument.Parse(_output.ToString());
        row.RootElement.ValueKind.ShouldBe(JsonValueKind.Object);
        row.RootElement.EnumerateObject().Select(p => p.Name).ShouldBe(["id", "myVote", "myIsRequired"]);
        row.RootElement.GetProperty("id").GetInt32().ShouldBe(42);
        row.RootElement.GetProperty("myVote").GetString().ShouldBe("waitingForAuthor");
        row.RootElement.GetProperty("myIsRequired").ValueKind.ShouldBe(JsonValueKind.False);
    }

    [Fact]
    public async Task InvokeAsync_Approved_Reapproves()
    {
        await using var services = Services(Scripted());

        var exitCode = await CliHost.InvokeAsync(["pr", "vote", "42", "--vote", "approved"], services);

        exitCode.ShouldBe(0);
        _sent.ShouldBe(new PullRequestVoteChange(10, true, false));
    }

    [Fact]
    public async Task InvokeAsync_NoVote_Resets()
    {
        await using var services = Services(Scripted());

        var exitCode = await CliHost.InvokeAsync(["pr", "vote", "42", "--vote", "noVote"], services);

        exitCode.ShouldBe(0);
        _sent.ShouldBe(new PullRequestVoteChange(0, false, false));
        using var row = JsonDocument.Parse(_output.ToString());
        row.RootElement.GetProperty("myVote").GetString().ShouldBe("noVote");
    }

    [Theory]
    [InlineData]
    [InlineData("--vote", "Approved")]
    [InlineData("--vote", "10")]
    [InlineData("--vote", "reset")]
    public async Task InvokeAsync_UsageError_SendsNothing(params string[] voteArgs)
    {
        var fake = Scripted();
        await using var services = Services(fake);

        var exitCode = await CliHost.InvokeAsync(["pr", "vote", "42", .. voteArgs], services);

        exitCode.ShouldBe(3);
        _output.ToString().ShouldContain(Values);
        fake.Calls.ShouldBeEmpty();
        _identity.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task InvokeAsync_AnswerShowsAnotherVote_ExitsRejected()
    {
        var fake = Scripted();
        fake.SetVote = (_, _, id, _) => Reviewer(id, -5);
        await using var services = Services(fake);

        var exitCode = await CliHost.InvokeAsync(["pr", "vote", "42", "--vote", "approved"], services);

        exitCode.ShouldBe(1);
        _output.ToString().ShouldContain("left the vote at waitingForAuthor");
    }

    [Fact]
    public async Task InvokeAsync_ServerRefusal_PrintsTheMessageAndExits1()
    {
        var fake = Scripted();
        fake.SetVote = (_, _, _, _) => throw new RejectedException("You cannot vote on draft pull requests.");
        await using var services = Services(fake);

        var exitCode = await CliHost.InvokeAsync(["pr", "vote", "42", "--vote", "approved"], services);

        exitCode.ShouldBe(1);
        _output.ToString().ShouldContain("draft pull requests");
    }

    [Fact]
    public async Task InvokeAsync_UnknownPullRequest_ExitsRejectedBeforeTheVote()
    {
        var fake = Scripted();
        fake.GetById = _ => throw new RejectedException("TF401180: The requested pull request was not found.");
        await using var services = Services(fake);

        var exitCode = await CliHost.InvokeAsync(["pr", "vote", "42", "--vote", "approved"], services);

        exitCode.ShouldBe(1);
        _output.ToString().ShouldContain("TF401180");
        fake.Calls.ShouldBe(["GetById(42)"]);
    }

    [Fact]
    public async Task InvokeAsync_Denied_Exits5()
    {
        var fake = Scripted();
        fake.SetVote = (_, _, _, _) => throw new DeniedException("401 (Unauthorized)");
        await using var services = Services(fake);

        var exitCode = await CliHost.InvokeAsync(["pr", "vote", "42", "--vote", "approved"], services);

        exitCode.ShouldBe(5);
    }

    private static PullRequestReviewer Reviewer(string id, int vote) => new()
    {
        Id = id,
        DisplayName = "Jane Doe",
        Vote = vote,
        IsRequired = false,
    };

    private ServiceProvider Services(ScriptedPullRequestClient fake) =>
        new ServiceCollection()
            .AddSingleton<IAzureDevOpsPullRequestClient>(fake)
            .AddSingleton<IIdentityClient>(_identity)
            .AddSingleton(sp => new IdentityResolver(sp.GetRequiredService<IIdentityClient>(), TestPersonCache.Create()))
            .BuildServiceProvider();

    private ScriptedPullRequestClient Scripted() => new()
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
        SetVote = (_, _, id, change) =>
        {
            _sent = change;
            return Reviewer(id, change.Vote);
        },
    };
}
