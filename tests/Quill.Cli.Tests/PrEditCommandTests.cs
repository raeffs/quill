using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Quill.Core;
using Quill.Core.Models;
using Quill.Tests.Shared.Fakes;
using Shouldly;

namespace Quill.Cli.Tests;

[Collection(nameof(ProcessStateCollection))]
public sealed class PrEditCommandTests : IDisposable
{
#pragma warning disable CA2213 // The process owns the original console streams; this class only puts them back
    private readonly TextWriter _originalOut = Console.Out;
    private readonly TextReader _originalIn = Console.In;
#pragma warning restore CA2213
    private readonly StringWriter _output = new();
    private readonly string _directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
    private PullRequestEdit? _sent;

    public PrEditCommandTests()
    {
        Directory.CreateDirectory(_directory);
        Console.SetOut(_output);
    }

    public void Dispose()
    {
        Console.SetOut(_originalOut);
        Console.SetIn(_originalIn);
        Environment.ExitCode = 0;
        _output.Dispose();
        Directory.Delete(_directory, true);
    }

    [Fact]
    public async Task InvokeAsync_Title_EditsAndPrintsOneRow()
    {
        var fake = Scripted();
        await using var services = Services(fake);

        var exitCode = await CliHost.InvokeAsync(["pr", "edit", "42", "--title", "New title"], services);

        exitCode.ShouldBe(0);
        _sent.ShouldBe(new PullRequestEdit("New title", null));
        fake.Calls.ShouldBe(["GetById(42)", "Edit(42,importer)"]);
        using var row = JsonDocument.Parse(_output.ToString());
        row.RootElement.ValueKind.ShouldBe(JsonValueKind.Object);
        foreach (var key in new[] { "workItems", "threads", "myVote", "myIsRequired" })
        {
            row.RootElement.TryGetProperty(key, out _).ShouldBeFalse(key);
        }

        row.RootElement.GetProperty("reviewers").GetArrayLength().ShouldBe(1);
        row.RootElement.GetProperty("title").GetString().ShouldBe("Stored title");
    }

    [Fact]
    public async Task InvokeAsync_DescriptionFile_SendsTheTextOfTheFile()
    {
        var path = Path.Combine(_directory, "description.md");
        await File.WriteAllTextAsync(path, "  one\r\ntwo\n\n", TestContext.Current.CancellationToken);
        var fake = Scripted();
        await using var services = Services(fake);

        var exitCode = await CliHost.InvokeAsync(["pr", "edit", "42", "--description-file", path], services);

        exitCode.ShouldBe(0);
        _sent.ShouldBe(new PullRequestEdit(null, "  one\r\ntwo\n\n"));
    }

    [Fact]
    public async Task InvokeAsync_DescriptionFromStdin_SendsStdin()
    {
        using var stdin = new StringReader("Why.\n");
        Console.SetIn(stdin);
        var fake = Scripted();
        await using var services = Services(fake);

        var exitCode = await CliHost.InvokeAsync(
            ["pr", "edit", "42", "--title", "New title", "--description-file", "-"],
            services);

        exitCode.ShouldBe(0);
        _sent.ShouldBe(new PullRequestEdit("New title", "Why.\n"));
        fake.Calls.Count(call => call.StartsWith("Edit(", StringComparison.Ordinal)).ShouldBe(1);
    }

    [Fact]
    public async Task InvokeAsync_EmptyDescriptionFile_ClearsTheDescription()
    {
        var path = Path.Combine(_directory, "empty.md");
        await File.WriteAllTextAsync(path, string.Empty, TestContext.Current.CancellationToken);
        var fake = Scripted();
        await using var services = Services(fake);

        var exitCode = await CliHost.InvokeAsync(["pr", "edit", "42", "--description-file", path], services);

        exitCode.ShouldBe(0);
        _sent.ShouldBe(new PullRequestEdit(null, string.Empty));
    }

    [Fact]
    public async Task InvokeAsync_MissingDescriptionFile_ExitsUsageAndSendsNothing()
    {
        var fake = Scripted();
        await using var services = Services(fake);

        var exitCode = await CliHost.InvokeAsync(
            ["pr", "edit", "42", "--title", "New title", "--description-file", Path.Combine(_directory, "missing.md")],
            services);

        exitCode.ShouldBe(3);
        _output.ToString().ShouldContain("File not found");
        fake.Calls.ShouldBeEmpty();
    }

    [Theory]
    [InlineData]
    [InlineData("--title", " ")]
    public async Task InvokeAsync_UsageError_SendsNothing(params string[] flags)
    {
        var fake = Scripted();
        await using var services = Services(fake);

        var exitCode = await CliHost.InvokeAsync(["pr", "edit", "42", .. flags], services);

        exitCode.ShouldBe(3);
        fake.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task InvokeAsync_ServerRefusal_PrintsTheMessageAndExits1()
    {
        const string message = "TF401181: The pull request cannot be edited due to its state.";
        var fake = Scripted();
        fake.Edit = (_, _, _) => throw new RejectedException(message);
        await using var services = Services(fake);

        var exitCode = await CliHost.InvokeAsync(["pr", "edit", "42", "--title", "New title"], services);

        exitCode.ShouldBe(1);
        _output.ToString().ShouldContain(message);
    }

    [Fact]
    public async Task InvokeAsync_UnknownPullRequest_ExitsRejectedBeforeTheEdit()
    {
        const string message = "TF401180: The requested pull request was not found.";
        var fake = Scripted();
        fake.GetById = _ => throw new RejectedException(message);
        await using var services = Services(fake);

        var exitCode = await CliHost.InvokeAsync(["pr", "edit", "42", "--title", "New title"], services);

        exitCode.ShouldBe(1);
        _output.ToString().ShouldContain(message);
        fake.Calls.ShouldBe(["GetById(42)"]);
    }

    private static ServiceProvider Services(ScriptedPullRequestClient fake) =>
        new ServiceCollection().AddSingleton<IAzureDevOpsPullRequestClient>(fake).BuildServiceProvider();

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
