using Microsoft.Extensions.Logging.Abstractions;
using Quill.Core.Actions.Backlog;
using Quill.Core.Markdown;
using Quill.Core.Models;
using Quill.Tests.Shared;
using Quill.Tests.Shared.Fakes;
using Shouldly;

namespace Quill.Core.Tests.Actions.Backlog;

public class CreateActionTests
{
    private const string ValidFile = "---\nid: 0\ntitle: T\ntype: Task\nparentId: 42\n---\n\nbody\n";
    private const string LinkingFile = "---\nid: 0\ntitle: T\ntype: Task\nparentId: 42\n---\n\nSee [the bug](#123).\n";

    private static readonly QuillConfig Config = new()
    {
        ServerUrl = TestConstants.ServerUrl,
        Collection = TestConstants.Collection,
        Project = TestConstants.Project,
        AllowedStates = ["New"],
    };

    private readonly List<string> _saved = [];

    [Theory]
    [InlineData("id: 5\ntitle: T\ntype: Task\nparentId: 42", "Work item id must be 0 for creation.")]
    [InlineData("id: 0\ntitle: ' '\ntype: Task\nparentId: 42", "Frontmatter must contain a non-empty 'title' field.")]
    [InlineData("id: 0\ntitle: T\nparentId: 42", "Frontmatter must contain a 'type' field.")]
    [InlineData("id: 0\ntitle: T\ntype: Epic\nparentId: 42", "Type must be one of: Feature, Product Backlog Item, Bug, Task.")]
    [InlineData("id: 0\ntitle: T\ntype: epic\nparentId: 42", "Type must be one of: Feature, Product Backlog Item, Bug, Task.")]
    [InlineData("id: 0\ntitle: T\ntype: ' bug '\nparentId: 42", "Type must be one of: Feature, Product Backlog Item, Bug, Task.")]
    [InlineData("id: 0\ntitle: T\ntype: Task", "Frontmatter must contain a positive 'parentId' field.")]
    [InlineData("id: 0\ntitle: T\ntype: Task\nparentId: 0", "Frontmatter must contain a positive 'parentId' field.")]
    [InlineData("id: 0\ntitle: T\ntype: Task\nparentId: -1", "Frontmatter must contain a positive 'parentId' field.")]
    public async Task RunAsync_BadFrontmatter_ThrowsBeforeAnyRequest(string frontmatter, string message)
    {
        var client = new FakeAzureDevOpsClient();

        var ex = await Should.ThrowAsync<UsageException>(() => CreateAction.RunAsync(client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), $"---\n{frontmatter}\n---\n\nbody\n", null, Save));

        ex.Message.ShouldBe(message);
        client.Calls.ShouldBeEmpty();
        _saved.ShouldBeEmpty();
    }

    [Fact]
    public async Task RunAsync_ParentAssignedToSomeoneElse_Throws()
    {
        var client = new FakeAzureDevOpsClient();
        client.Add(Parent(assignedToId: "other-user-id"));

        var ex = await Should.ThrowAsync<RejectedException>(() => CreateAction.RunAsync(client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), ValidFile, null, Save));

        ex.Message.ShouldBe("Parent work item assignee does not match the current user.");
        client.CreateCall.ShouldBeNull();
        _saved.ShouldBeEmpty();
    }

    [Fact]
    public async Task RunAsync_ValidFile_CreatesUnderTheParentAndReturnsTheRewrittenFile()
    {
        var client = new FakeAzureDevOpsClient();
        client.Add(Parent());
        var identity = new ScriptedIdentityClient();

        var row = await CreateAction.RunAsync(client, new IdentityResolver(identity, TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), ValidFile, null, Save);

        row.Id.ShouldBe(1000);
        row.Title.ShouldBe("T");
        _saved.ShouldHaveSingleItem().ShouldStartWith("---");
        _saved.ShouldHaveSingleItem().ShouldContain("id: 1000");
        client.CreateCall!.Assignee.ShouldBe(new Identity("user-1", "Jane Doe", null, false));
        identity.Calls.ShouldBe(["GetCurrentUser"]);
    }

    [Fact]
    public async Task RunAsync_NamedAssignee_WritesTheCombinedForm()
    {
        var client = new FakeAzureDevOpsClient();
        client.Add(Parent());
        var identity = new ScriptedIdentityClient
        {
            Search = (_, _) => [new IdentityMatch("id-2", "John Roe", @"CONTOSO\jroe", false)],
        };

        await CreateAction.RunAsync(client, new IdentityResolver(identity, TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), ValidFile, "John Roe", Save);

        client.CreateCall!.Assignee.ShouldBe(new Identity("id-2", "John Roe", @"CONTOSO\jroe", false));
    }

    [Fact]
    public async Task RunAsync_UnknownAssignee_CreatesNothing()
    {
        var client = new FakeAzureDevOpsClient();
        client.Add(Parent());

        await Should.ThrowAsync<RejectedException>(() => CreateAction.RunAsync(client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), ValidFile, "Nobody", Save));

        client.CreateCall.ShouldBeNull();
        _saved.ShouldBeEmpty();
    }

    [Fact]
    public async Task RunAsync_LinkRejectedAfterCreate_NamesTheCreatedItem()
    {
        var client = new FakeAzureDevOpsClient();
        client.Add(Parent());
        var rejected = new RejectedException("Work item 123 cannot be linked.");
        client.AddRelation = (_, _) => throw rejected;

        var ex = await Should.ThrowAsync<RejectedException>(() => CreateAction.RunAsync(client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), LinkingFile, null, Save));

        ex.Message.ShouldBe("Created work item 1000, but linking it to 123 failed: Work item 123 cannot be linked.");
        ex.InnerException.ShouldBeSameAs(rejected);
    }

    [Fact]
    public async Task RunAsync_LinkRejectedAfterCreate_SavesTheFileWithTheIdFirst()
    {
        var client = new FakeAzureDevOpsClient();
        client.Add(Parent());
        client.AddRelation = (_, _) => throw new RejectedException("Work item 123 cannot be linked.");
        List<string> callsAtSave = [];

        await Should.ThrowAsync<RejectedException>(() => CreateAction.RunAsync(client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), LinkingFile, null, content =>
        {
            callsAtSave = [.. client.Calls];
            return Save(content);
        }));

        _saved.ShouldHaveSingleItem().ShouldContain("id: 1000");
        callsAtSave.ShouldContain("CreateWorkItem", StringComparer.Ordinal);
        callsAtSave.ShouldNotContain("AddRelation(1000,123)", StringComparer.Ordinal);
        client.Calls.ShouldContain("AddRelation(1000,123)", StringComparer.Ordinal);
    }

    [Fact]
    public async Task RunAsync_SaveFails_NamesTheCreatedItemAndSendsNoLink()
    {
        var client = new FakeAzureDevOpsClient();
        client.Add(Parent());
        var failure = new UsageException("Cannot write item.md: Access denied.");

        var ex = await Should.ThrowAsync<UsageException>(() => CreateAction.RunAsync(client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), LinkingFile, null, _ => throw failure));

        ex.Message.ShouldBe("Created work item 1000, but writing the file failed: Cannot write item.md: Access denied.");
        ex.InnerException.ShouldBeSameAs(failure);
        client.Calls.ShouldNotContain("AddRelation(1000,123)", StringComparer.Ordinal);
    }

    [Fact]
    public async Task RunAsync_AssigneeIsAGroup_ThrowsAndCreatesNothing()
    {
        var client = new FakeAzureDevOpsClient();
        client.Add(Parent());
        var identity = new ScriptedIdentityClient { Search = (_, _) => [new IdentityMatch("id-3", @"[Fabrikam]\Contoso Platform", null, true)] };

        var ex = await Should.ThrowAsync<RejectedException>(() => CreateAction.RunAsync(client, new IdentityResolver(identity, TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), ValidFile, "Contoso Platform", Save));

        ex.Message.ShouldBe("--assignee 'Contoso Platform' matches only groups. Groups are not accepted; name a person.");
        client.CreateCall.ShouldBeNull();
        _saved.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("bug", "Bug", "Feature")]
    [InlineData("BUG", "Bug", "Feature")]
    [InlineData("task", "Task", "Product Backlog Item")]
    public async Task RunAsync_TypeInAnotherCase_SendsAndWritesTheCanonicalType(string written, string canonical, string parentType)
    {
        var client = new FakeAzureDevOpsClient();
        client.Add(Parent(type: parentType));
        var file = $"---\nid: 0\ntitle: T\ntype: {written}\nparentId: 42\n---\n\nbody\n";

        var row = await CreateAction.RunAsync(client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), file, null, Save);

        client.CreateCall!.Type.ShouldBe(canonical);
        _saved.ShouldHaveSingleItem().ShouldContain($"type: {canonical}", Case.Sensitive);
    }

    [Fact]
    public async Task RunAsync_TypeInAnotherCaseUnderTheWrongParent_NamesTheCanonicalType()
    {
        var client = new FakeAzureDevOpsClient();
        client.Add(Parent());
        var file = "---\nid: 0\ntitle: T\ntype: bug\nparentId: 42\n---\n\nbody\n";

        var ex = await Should.ThrowAsync<RejectedException>(() => CreateAction.RunAsync(client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), file, null, Save));

        ex.Message.ShouldBe("A Bug needs a parent of type Feature, but the parent is a 'Product Backlog Item'.");
        client.CreateCall.ShouldBeNull();
        _saved.ShouldBeEmpty();
    }

    [Fact]
    public async Task RunAsync_LinkToWorkItemZero_ThrowsBeforeAnyRequest()
    {
        var client = new FakeAzureDevOpsClient();
        var identity = new ScriptedIdentityClient();

        var ex = await Should.ThrowAsync<UsageException>(() => CreateAction.RunAsync(client, new IdentityResolver(identity, TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), "---\nid: 0\ntitle: T\ntype: Task\nparentId: 42\n---\n\nSee [the bug](#0).\n", null, Save));

        ex.Message.ShouldBe("Work item link '[the bug](#0)' must name a positive ID.");
        client.Calls.ShouldBeEmpty();
        _saved.ShouldBeEmpty();
        identity.Calls.ShouldBeEmpty();
    }

    private Task Save(string content)
    {
        _saved.Add(content);
        return Task.CompletedTask;
    }

    private static WorkItem Parent(string assignedToId = "user-1", string type = "Product Backlog Item") => new()
    {
        Id = 42,
        Type = type,
        Title = "The parent",
        State = "New",
        AssignedToId = assignedToId,
    };
}
