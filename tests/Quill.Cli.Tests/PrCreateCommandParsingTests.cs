using Shouldly;

namespace Quill.Cli.Tests;

public class PrCreateCommandParsingTests
{
    [Fact]
    public void Parse_RequiredFlagsOnly_LeavesTheRestUnset()
    {
        // Arrange + Act
        var parseResult = CliHost.Parse(
            ["pr", "create", "--repo", "importer", "--source-branch", "feat/x", "--title", "Add the importer"],
            TestServices.Empty);

        // Assert
        parseResult.Errors.ShouldBeEmpty();
        parseResult.GetValue<string?>("--repo").ShouldBe("importer");
        parseResult.GetValue<string?>("--source-branch").ShouldBe("feat/x");
        parseResult.GetValue<string?>("--title").ShouldBe("Add the importer");
        parseResult.GetValue<string?>("--target-branch").ShouldBeNull();
        parseResult.GetValue<string?>("--description-file").ShouldBeNull();
        parseResult.GetValue<int[]>("--work-item").ShouldBeEmpty();
    }

    [Theory]
    [InlineData("--repo")]
    [InlineData("--source-branch")]
    [InlineData("--title")]
    public void Parse_MissingRequiredFlag_ProducesError(string missing)
    {
        // Arrange
        var args = new List<string> { "pr", "create" };
        foreach (var flag in new[] { "--repo", "--source-branch", "--title" })
        {
            if (!string.Equals(flag, missing, StringComparison.Ordinal))
            {
                args.Add(flag);
                args.Add("value");
            }
        }

        // Act
        var parseResult = CliHost.Parse(args.ToArray(), TestServices.Empty);

        // Assert
        parseResult.Errors.ShouldNotBeEmpty();
    }

    [Theory]
    [InlineData("--repo", "")]
    [InlineData("--source-branch", " ")]
    [InlineData("--title", "")]
    public void Parse_EmptyRequiredValue_NamesTheFlag(string flag, string value)
    {
        var args = new List<string> { "pr", "create" };
        foreach (var name in new[] { "--repo", "--source-branch", "--title" })
        {
            args.Add(name);
            args.Add(string.Equals(name, flag, StringComparison.Ordinal) ? value : "Contoso");
        }

        var parseResult = CliHost.Parse(args.ToArray(), TestServices.Empty);

        parseResult.Errors.ShouldHaveSingleItem().Message.ShouldBe($"{flag} must not be empty.");
    }

    [Fact]
    public void Parse_WorkItem_IsRepeatable()
    {
        // Arrange + Act
        var parseResult = CliHost.Parse(
            [
                "pr", "create",
                "--repo", "importer",
                "--source-branch", "feat/x",
                "--title", "Add the importer",
                "--work-item", "2001",
                "--work-item", "2002",
            ],
            TestServices.Empty);

        // Assert
        parseResult.Errors.ShouldBeEmpty();
        parseResult.GetValue<int[]>("--work-item").ShouldBe([2001, 2002]);
    }

    [Fact]
    public void Parse_TargetBranchAndDescriptionFile_AreRead()
    {
        // Arrange + Act
        var parseResult = CliHost.Parse(
            [
                "pr", "create",
                "--repo", "importer",
                "--source-branch", "feat/x",
                "--title", "Add the importer",
                "--target-branch", "develop",
                "--description-file", "-",
            ],
            TestServices.Empty);

        // Assert
        parseResult.Errors.ShouldBeEmpty();
        parseResult.GetValue<string?>("--target-branch").ShouldBe("develop");
        parseResult.GetValue<string?>("--description-file").ShouldBe("-");
    }

    [Theory]
    [InlineData("--work-item must be a positive integer.", "--work-item", "0")]
    [InlineData("--work-item must be a positive integer.", "--work-item", "5", "--work-item", "0")]
    [InlineData("--description-file must not be empty.", "--description-file", " ")]
    public void Parse_ValueQuillCanRefuseItself_ProducesTheMessage(string message, params string[] flags)
    {
        var parseResult = CliHost.Parse(
            ["pr", "create", "--repo", "Contoso", "--source-branch", "feature/login", "--title", "Add the login", .. flags],
            TestServices.Empty);

        parseResult.Errors.Select(e => e.Message).ShouldContain(message, StringComparer.Ordinal);
    }

    [Fact]
    public void Parse_TwoPositiveWorkItems_IsAccepted()
    {
        var parseResult = CliHost.Parse(
            ["pr", "create", "--repo", "Contoso", "--source-branch", "feature/login", "--title", "Add the login", "--work-item", "5", "--work-item", "6"],
            TestServices.Empty);

        parseResult.Errors.ShouldBeEmpty();
    }
}
