using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Quill.Core;
using Quill.Core.Models;
using Quill.Tests.Shared.Fakes;
using Shouldly;

namespace Quill.Cli.Tests;

[Collection(nameof(ProcessStateCollection))]
public sealed class PrReplyCommandTests : IDisposable
{
#pragma warning disable CA2213 // The process owns the original console streams; this class only puts them back
    private readonly TextWriter _originalOut = Console.Out;
    private readonly TextReader _originalIn = Console.In;
#pragma warning restore CA2213
    private readonly StringWriter _output = new();
    private readonly string _directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
    private string? _sent;

    public PrReplyCommandTests()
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
    public async Task InvokeAsync_TextFile_PostsTheFileTextAndPrintsOneCommentRow()
    {
        var path = Path.Combine(_directory, "reply.md");
        await File.WriteAllTextAsync(path, "Done in 1a2b3c4.\n", TestContext.Current.CancellationToken);
        var fake = Scripted();
        await using var services = Services(fake);

        var exitCode = await CliHost.InvokeAsync(["pr", "reply", "42", "7", "--text-file", path], services);

        exitCode.ShouldBe(0);
        _sent.ShouldBe("Done in 1a2b3c4.\n");
        fake.Calls.ShouldBe(["GetById(42)", "Reply(42,importer,7)"]);
        using var row = JsonDocument.Parse(_output.ToString());
        row.RootElement.ValueKind.ShouldBe(JsonValueKind.Object);
        foreach (var key in new[] { "id", "author", "createdDate", "lastUpdatedDate", "usersLiked", "text" })
        {
            row.RootElement.TryGetProperty(key, out _).ShouldBeTrue(key);
        }

        row.RootElement.GetProperty("text").GetString().ShouldBe("Done in 1a2b3c4.\n");
    }

    [Fact]
    public async Task InvokeAsync_Dash_PostsStdin()
    {
        using var stdin = new StringReader("From stdin.\n");
        Console.SetIn(stdin);
        var fake = Scripted();
        await using var services = Services(fake);

        var exitCode = await CliHost.InvokeAsync(["pr", "reply", "42", "7", "--text-file", "-"], services);

        exitCode.ShouldBe(0);
        _sent.ShouldBe("From stdin.\n");
    }

    [Fact]
    public async Task InvokeAsync_FileDoesNotExist_ExitsUsageAndSendsNothing()
    {
        var fake = Scripted();
        await using var services = Services(fake);

        var exitCode = await CliHost.InvokeAsync(
            ["pr", "reply", "42", "7", "--text-file", Path.Combine(_directory, "missing.md")],
            services);

        exitCode.ShouldBe(3);
        fake.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task InvokeAsync_EmptyStdin_ExitsUsageAndSendsNothing()
    {
        using var stdin = new StringReader(string.Empty);
        Console.SetIn(stdin);
        var fake = Scripted();
        await using var services = Services(fake);

        var exitCode = await CliHost.InvokeAsync(["pr", "reply", "42", "7", "--text-file", "-"], services);

        exitCode.ShouldBe(3);
        _output.ToString().ShouldContain("The reply text is empty.");
        fake.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task InvokeAsync_UnknownThread_PrintsTheServerMessageAndExits1()
    {
        const string message = "The comment thread with ID '99' does not exist, or you do not have permission to access it. (500)";
        using var stdin = new StringReader("Done.");
        Console.SetIn(stdin);
        var fake = Scripted();
        fake.Reply = (_, _, _, _) => throw new RejectedException(message);
        await using var services = Services(fake);

        var exitCode = await CliHost.InvokeAsync(["pr", "reply", "42", "99", "--text-file", "-"], services);

        exitCode.ShouldBe(1);
        _output.ToString().ShouldContain(message);
    }

    private static ServiceProvider Services(ScriptedPullRequestClient fake) =>
        new ServiceCollection().AddSingleton<IAzureDevOpsPullRequestClient>(fake).BuildServiceProvider();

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
        Reply = (_, _, _, content) =>
        {
            _sent = content;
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
