using Shouldly;

namespace Quill.Cli.Tests;

public class PrEditCommandParsingTests
{
    [Fact]
    public void Parse_TitleAlone_IsAccepted()
    {
        var parseResult = CliHost.Parse(["pr", "edit", "42", "--title", "New title"], TestServices.Empty);

        parseResult.Errors.ShouldBeEmpty();
        parseResult.GetValue<int>("pr-id").ShouldBe(42);
        parseResult.GetValue<string?>("--title").ShouldBe("New title");
    }

    [Theory]
    [InlineData("description.md")]
    [InlineData("-")]
    public void Parse_DescriptionFileAlone_IsAccepted(string path)
    {
        var parseResult = CliHost.Parse(["pr", "edit", "42", "--description-file", path], TestServices.Empty);

        parseResult.Errors.ShouldBeEmpty();
        parseResult.GetValue<string?>("--description-file").ShouldBe(path);
    }

    [Fact]
    public void Parse_Both_IsAccepted()
    {
        var parseResult = CliHost.Parse(
            ["pr", "edit", "42", "--title", "New title", "--description-file", "-"],
            TestServices.Empty);

        parseResult.Errors.ShouldBeEmpty();
    }

    [Fact]
    public void Parse_NeitherFlag_ProducesTheMessage()
    {
        var parseResult = CliHost.Parse(["pr", "edit", "42"], TestServices.Empty);

        parseResult.Errors.Select(e => e.Message).ShouldBe(["pr edit needs --title, --description-file or both."]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Parse_BlankTitle_ProducesTheMessage(string title)
    {
        var parseResult = CliHost.Parse(["pr", "edit", "42", "--title", title], TestServices.Empty);

        parseResult.Errors.Select(e => e.Message).ShouldContain("--title must not be empty.", StringComparer.Ordinal);
    }

    [Fact]
    public void Parse_BlankDescriptionFile_ProducesTheMessage()
    {
        var parseResult = CliHost.Parse(["pr", "edit", "42", "--description-file", string.Empty], TestServices.Empty);

        parseResult.Errors.Select(e => e.Message).ShouldContain("--description-file must not be empty.", StringComparer.Ordinal);
    }

    [Fact]
    public void Parse_IdQuillCanRefuseItself_ProducesTheMessage()
    {
        var parseResult = CliHost.Parse(["pr", "edit", "0", "--title", "x"], TestServices.Empty);

        parseResult.Errors.Select(e => e.Message).ShouldContain("pr-id must be a positive integer.", StringComparer.Ordinal);
    }

    [Theory]
    [InlineData("--title", "x", "--repo", "importer")]
    [InlineData("--description", "Why")]
    [InlineData("--title", "x", "--append")]
    public void Parse_FlagThatDoesNotExist_ProducesError(params string[] flags)
    {
        var parseResult = CliHost.Parse(["pr", "edit", "42", .. flags], TestServices.Empty);

        parseResult.Errors.ShouldNotBeEmpty();
    }
}
