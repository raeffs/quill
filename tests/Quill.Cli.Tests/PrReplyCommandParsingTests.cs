using Shouldly;

namespace Quill.Cli.Tests;

public class PrReplyCommandParsingTests
{
    [Fact]
    public void Parse_IdsAndTextFile_AreRead()
    {
        var parseResult = CliHost.Parse(["pr", "reply", "42", "7", "--text-file", "-"], TestServices.Empty);

        parseResult.Errors.ShouldBeEmpty();
        parseResult.GetValue<int>("pr-id").ShouldBe(42);
        parseResult.GetValue<int>("thread-id").ShouldBe(7);
        parseResult.GetValue<string?>("--text-file").ShouldBe("-");
    }

    [Fact]
    public void Parse_MissingTextFile_ProducesError()
    {
        var parseResult = CliHost.Parse(["pr", "reply", "42", "7"], TestServices.Empty);

        parseResult.Errors.ShouldNotBeEmpty();
    }

    [Fact]
    public void Parse_MissingThreadId_ProducesError()
    {
        var parseResult = CliHost.Parse(["pr", "reply", "42", "--text-file", "-"], TestServices.Empty);

        parseResult.Errors.ShouldNotBeEmpty();
    }

    [Theory]
    [InlineData("pr-id must be a positive integer.", "0", "7", "--text-file", "-")]
    [InlineData("thread-id must be a positive integer.", "42", "0", "--text-file", "-")]
    [InlineData("--text-file must not be empty.", "42", "7", "--text-file", " ")]
    public void Parse_ValueQuillCanRefuseItself_ProducesTheMessage(string message, params string[] args)
    {
        var parseResult = CliHost.Parse(["pr", "reply", .. args], TestServices.Empty);

        parseResult.Errors.Select(e => e.Message).ShouldContain(message, StringComparer.Ordinal);
    }

    [Theory]
    [InlineData("42", "7", "--text", "Done")]
    [InlineData("42", "7", "--text-file", "-", "--repo", "importer")]
    public void Parse_TextOrRepoFlag_ProducesError(params string[] args)
    {
        var parseResult = CliHost.Parse(["pr", "reply", .. args], TestServices.Empty);

        parseResult.Errors.ShouldNotBeEmpty();
    }
}
