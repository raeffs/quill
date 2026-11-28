using Shouldly;

namespace Quill.Cli.Tests;

public class WiCreateCommandParsingTests
{
    [Fact]
    public void Parse_WiCreateTask_IsParseError()
    {
        CliHost.Parse(["wi", "create-task", "42", "Some title"], TestServices.Empty).Errors.ShouldNotBeEmpty();
    }

    [Fact]
    public void Parse_RequiredFlagsOnly_LeavesTheRestUnset()
    {
        // Arrange + Act
        var parseResult = CliHost.Parse(
            ["wi", "create", "--type", "Task", "--title", "Do it", "--parent", "42"],
            TestServices.Empty);

        // Assert
        parseResult.Errors.ShouldBeEmpty();
        parseResult.GetValue<string?>("--type").ShouldBe("Task");
        parseResult.GetValue<string?>("--title").ShouldBe("Do it");
        parseResult.GetValue<int>("--parent").ShouldBe(42);
        parseResult.GetValue<string?>("--description-file").ShouldBeNull();
        parseResult.GetValue<string?>("--assignee").ShouldBeNull();
        parseResult.GetValue<string[]>("--tag").ShouldBeEmpty();
        parseResult.GetValue<int[]>("--predecessor").ShouldBeEmpty();
    }

    [Theory]
    [InlineData("--type")]
    [InlineData("--title")]
    [InlineData("--parent")]
    public void Parse_MissingRequiredFlag_ProducesError(string missing)
    {
        // Arrange
        var args = new List<string> { "wi", "create" };
        foreach (var (flag, value) in new[] { ("--type", "Task"), ("--title", "t"), ("--parent", "42") })
        {
            if (!string.Equals(flag, missing, StringComparison.Ordinal))
            {
                args.Add(flag);
                args.Add(value);
            }
        }

        // Act
        var parseResult = CliHost.Parse(args.ToArray(), TestServices.Empty);

        // Assert
        parseResult.Errors.ShouldNotBeEmpty();
    }

    [Theory]
    [InlineData("task")]
    [InlineData("product backlog item")]
    [InlineData("BUG")]
    [InlineData("Feature")]
    [InlineData("feature")]
    public void Parse_TypeInAnyCase_IsAccepted(string type)
    {
        CliHost.Parse(Args(type), TestServices.Empty).Errors.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Epic")]
    [InlineData("PBI")]
    public void Parse_TypeOutsideHierarchy_IsParseError(string type)
    {
        var parseResult = CliHost.Parse(Args(type), TestServices.Empty);

        parseResult.Errors.ShouldHaveSingleItem().Message.ShouldContain("Feature, Product Backlog Item, Bug, Task");
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    public void Parse_ParentBelowOne_IsParseError(string parent)
    {
        var parseResult = CliHost.Parse(["wi", "create", "--type", "Task", "--title", "t", "--parent", parent], TestServices.Empty);

        parseResult.Errors.ShouldHaveSingleItem().Message.ShouldBe("--parent must be a positive integer.");
    }

    [Fact]
    public void Parse_DescriptionFileAndAssignee_AreRead()
    {
        // Arrange + Act
        var parseResult = CliHost.Parse(
            [.. Args("Task"), "--description-file", "-", "--assignee", "Jane Doe"],
            TestServices.Empty);

        // Assert
        parseResult.Errors.ShouldBeEmpty();
        parseResult.GetValue<string?>("--description-file").ShouldBe("-");
        parseResult.GetValue<string?>("--assignee").ShouldBe("Jane Doe");
    }

    [Fact]
    public void Parse_TagRepeated_IsRead()
    {
        var parseResult = CliHost.Parse([.. Args("Task"), "--tag", "a", "--tag", "b"], TestServices.Empty);

        parseResult.Errors.ShouldBeEmpty();
        parseResult.GetValue<string[]>("--tag").ShouldBe(["a", "b"]);
    }

    [Fact]
    public void Parse_TagWithTwoValues_IsParseError()
    {
        CliHost.Parse([.. Args("Task"), "--tag", "a", "b"], TestServices.Empty).Errors.ShouldNotBeEmpty();
    }

    [Fact]
    public void Parse_PredecessorRepeated_IsRead()
    {
        var parseResult = CliHost.Parse([.. Args("Task"), "--predecessor", "10", "--predecessor", "11"], TestServices.Empty);

        parseResult.Errors.ShouldBeEmpty();
        parseResult.GetValue<int[]>("--predecessor").ShouldBe([10, 11]);
    }

    [Fact]
    public void Parse_PredecessorWithTwoValues_IsParseError()
    {
        CliHost.Parse([.. Args("Task"), "--predecessor", "10", "11"], TestServices.Empty).Errors.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task InvokeAsync_MissingType_Returns3()
    {
        var exitCode = await CliHost.InvokeAsync(["wi", "create", "--title", "t", "--parent", "42"], TestServices.Empty);

        exitCode.ShouldBe(3);
    }

    [Theory]
    [InlineData(" ", "--description-file", "notes.md", "--title must not be empty.")]
    [InlineData("Write the importer", "--description-file", "", "--description-file must not be empty.")]
    public void Parse_BlankTitleOrDescriptionFile_ProducesTheMessage(string title, string flag, string value, string message)
    {
        var parseResult = CliHost.Parse(["wi", "create", "--type", "Task", "--title", title, "--parent", "5", flag, value], TestServices.Empty);

        parseResult.Errors.Select(e => e.Message).ShouldContain(message, StringComparer.Ordinal);
    }

    [Fact]
    public void Parse_DescriptionFileDash_IsAccepted()
    {
        var parseResult = CliHost.Parse(["wi", "create", "--type", "Task", "--title", "Write the importer", "--parent", "5", "--description-file", "-"], TestServices.Empty);

        parseResult.Errors.ShouldBeEmpty();
    }

    private static string[] Args(string type) => ["wi", "create", "--type", type, "--title", "t", "--parent", "42"];
}
