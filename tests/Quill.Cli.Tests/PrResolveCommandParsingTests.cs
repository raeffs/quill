using Quill.Core;
using Shouldly;

namespace Quill.Cli.Tests;

public class PrResolveCommandParsingTests
{
    private const string Six = "active, fixed, wontFix, closed, byDesign, pending";

    public static TheoryData<string> KnownStatuses => [.. ThreadStatus.All];

    [Theory]
    [MemberData(nameof(KnownStatuses))]
    public void Parse_EachKnownStatus_IsAccepted(string status)
    {
        var parseResult = CliHost.Parse(["pr", "resolve", "42", "7", "--status", status], TestServices.Empty);

        parseResult.Errors.ShouldBeEmpty();
        parseResult.GetValue<int>("pr-id").ShouldBe(42);
        parseResult.GetValue<int>("thread-id").ShouldBe(7);
        parseResult.GetValue<string?>("--status").ShouldBe(status);
    }

    [Fact]
    public void Parse_MissingStatus_ListsTheSixValues()
    {
        var parseResult = CliHost.Parse(["pr", "resolve", "42", "7"], TestServices.Empty);

        parseResult.Errors.Select(e => e.Message).ShouldBe([$"--status is required and must be one of: {Six}."]);
    }

    [Fact]
    public void Parse_StatusWithoutValue_ListsTheSixValues()
    {
        var parseResult = CliHost.Parse(["pr", "resolve", "42", "7", "--status"], TestServices.Empty);

        parseResult.Errors.Select(e => e.Message).ShouldContain(
            $"--status is required and must be one of: {Six}.",
            StringComparer.Ordinal);
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("wontfix")]
    [InlineData("Fixed")]
    [InlineData("resolved")]
    [InlineData(" ")]
    public void Parse_UnknownStatus_ListsTheSixValues(string status)
    {
        var parseResult = CliHost.Parse(["pr", "resolve", "42", "7", "--status", status], TestServices.Empty);

        parseResult.Errors.Select(e => e.Message).ShouldContain($"--status must be one of: {Six}.", StringComparer.Ordinal);
    }

    [Fact]
    public void Parse_TwoStatuses_ProducesError()
    {
        var parseResult = CliHost.Parse(
            ["pr", "resolve", "42", "7", "--status", "fixed", "--status", "closed"],
            TestServices.Empty);

        parseResult.Errors.ShouldNotBeEmpty();
    }

    [Fact]
    public void Parse_MissingThreadId_ProducesError()
    {
        var parseResult = CliHost.Parse(["pr", "resolve", "42", "--status", "fixed"], TestServices.Empty);

        parseResult.Errors.ShouldNotBeEmpty();
    }

    [Theory]
    [InlineData("pr-id must be a positive integer.", "0", "7", "--status", "fixed")]
    [InlineData("thread-id must be a positive integer.", "42", "0", "--status", "fixed")]
    public void Parse_IdQuillCanRefuseItself_ProducesTheMessage(string message, params string[] args)
    {
        var parseResult = CliHost.Parse(["pr", "resolve", .. args], TestServices.Empty);

        parseResult.Errors.Select(e => e.Message).ShouldContain(message, StringComparer.Ordinal);
    }

    [Theory]
    [InlineData("42", "7", "--status", "fixed", "--text", "Done")]
    [InlineData("42", "7", "--status", "fixed", "--repo", "importer")]
    public void Parse_TextOrRepoFlag_ProducesError(params string[] args)
    {
        var parseResult = CliHost.Parse(["pr", "resolve", .. args], TestServices.Empty);

        parseResult.Errors.ShouldNotBeEmpty();
    }
}
