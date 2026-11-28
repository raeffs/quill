using Quill.Core;
using Shouldly;

namespace Quill.Cli.Tests;

public class PrVoteCommandParsingTests
{
    private const string Values = "approved, approvedWithSuggestions, waitingForAuthor, rejected, noVote";

    public static TheoryData<string> KnownVotes => [.. PullRequestVotes.All];

    [Theory]
    [MemberData(nameof(KnownVotes))]
    public void Parse_KnownVote_IsAccepted(string vote)
    {
        var parseResult = CliHost.Parse(["pr", "vote", "42", "--vote", vote], TestServices.Empty);

        parseResult.Errors.ShouldBeEmpty();
        parseResult.GetValue<int>("pr-id").ShouldBe(42);
        parseResult.GetValue<string?>("--vote").ShouldBe(vote);
    }

    [Fact]
    public void Parse_MissingVote_ProducesTheMessage()
    {
        var parseResult = CliHost.Parse(["pr", "vote", "42"], TestServices.Empty);

        parseResult.Errors.Select(e => e.Message).ShouldBe([$"--vote is required and must be one of: {Values}."]);
    }

    [Theory]
    [InlineData("Approved")]
    [InlineData("10")]
    [InlineData("reset")]
    [InlineData("novote")]
    [InlineData("")]
    public void Parse_UnknownVote_ProducesTheMessage(string vote)
    {
        var parseResult = CliHost.Parse(["pr", "vote", "42", "--vote", vote], TestServices.Empty);

        parseResult.Errors.Select(e => e.Message).ShouldContain($"--vote must be one of: {Values}.", StringComparer.Ordinal);
    }

    [Fact]
    public void Parse_IdQuillCanRefuseItself_ProducesTheMessage()
    {
        var parseResult = CliHost.Parse(["pr", "vote", "0", "--vote", "approved"], TestServices.Empty);

        parseResult.Errors.Select(e => e.Message).ShouldContain("pr-id must be a positive integer.", StringComparer.Ordinal);
    }

    [Theory]
    [InlineData("--vote", "approved", "--reviewer", "@me")]
    [InlineData("--vote", "approved", "--repo", "importer")]
    [InlineData("--reset")]
    [InlineData("--vote", "approved", "--yes")]
    public void Parse_FlagThatDoesNotExist_ProducesError(params string[] flags)
    {
        var parseResult = CliHost.Parse(["pr", "vote", "42", .. flags], TestServices.Empty);

        parseResult.Errors.ShouldNotBeEmpty();
    }
}
