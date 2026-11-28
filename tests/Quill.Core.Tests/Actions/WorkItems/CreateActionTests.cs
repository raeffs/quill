using Microsoft.Extensions.Logging.Abstractions;
using Quill.Core.Actions.WorkItems;
using Quill.Core.Markdown;
using Quill.Core.Models;
using Quill.Tests.Shared;
using Quill.Tests.Shared.Fakes;
using Shouldly;

namespace Quill.Core.Tests.Actions.WorkItems;

public class CreateActionTests
{
    private const int ParentId = 10;
    private const string ParentIterationPath = @"Proj\Sprint 7";
    private const string ParentAreaPath = @"Proj\Team A";

    private const string UrlLinkDescription =
        $"See [the bug]({TestConstants.ServerUrl}/{TestConstants.Collection}/{TestConstants.Project}/_workitems/edit/456).";

    private static readonly QuillConfig Config = new()
    {
        ServerUrl = TestConstants.ServerUrl,
        Collection = TestConstants.Collection,
        Project = TestConstants.Project,
        AllowedStates = ["Active", "New"],
    };

    [Fact]
    public async Task RunAsync_ParentOfWrongType_ThrowsNamingParentTypeAndCreatesNothing()
    {
        var client = Seed();

        var ex = await Should.ThrowAsync<RejectedException>(() => CreateAction.RunAsync(client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), Request("Product Backlog Item")));

        ex.Message.ShouldContain("'Product Backlog Item'");
        client.CreateCall.ShouldBeNull();
    }

    [Theory]
    [InlineData("New")]
    [InlineData("Closed")]
    public async Task RunAsync_ParentAssignedToSomeoneElseInAnyState_Creates(string parentState)
    {
        var client = Seed(parentState);

        var row = await CreateAction.RunAsync(client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), Request("Task"));

        row.Id.ShouldBe(1000);
    }

    [Fact]
    public async Task RunAsync_NoAssignee_CreatesUnassigned()
    {
        var client = Seed();

        var row = await CreateAction.RunAsync(client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), Request("Task"));

        client.CreateCall.ShouldNotBeNull().Assignee.ShouldBeNull();
        row.AssignedTo.ShouldBeNull();
    }

    [Fact]
    public async Task RunAsync_NamedAssignee_WritesTheCombinedForm()
    {
        var client = Seed();
        var identity = new ScriptedIdentityClient
        {
            Search = (_, _) => [new IdentityMatch("id-2", "John Roe", @"CONTOSO\jroe", false)],
        };

        await CreateAction.RunAsync(client, new IdentityResolver(identity, TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), Request("Task", assignee: "John Roe"));

        client.CreateCall.ShouldNotBeNull().Assignee.ShouldBe(new Identity("id-2", "John Roe", @"CONTOSO\jroe", false));
    }

    [Fact]
    public async Task RunAsync_AssigneeMe_WritesTheDisplayName()
    {
        var client = Seed();
        var identity = new ScriptedIdentityClient();

        await CreateAction.RunAsync(client, new IdentityResolver(identity, TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), Request("Task", assignee: "@me"));

        client.CreateCall.ShouldNotBeNull().Assignee.ShouldBe(new Identity("user-1", "Jane Doe", null, false));
        identity.Calls.ShouldBe(["GetCurrentUser"]);
    }

    [Fact]
    public async Task RunAsync_NoAssignee_SendsNoIdentityRequest()
    {
        var client = Seed();
        var identity = new ScriptedIdentityClient();

        await CreateAction.RunAsync(client, new IdentityResolver(identity, TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), Request("Task"));

        client.CreateCall.ShouldNotBeNull().Assignee.ShouldBeNull();
        identity.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task RunAsync_AmbiguousAssignee_CreatesNothing()
    {
        var client = Seed();
        var identity = new ScriptedIdentityClient
        {
            Search = (_, _) =>
            [
                new IdentityMatch("id-2", "John Roe", @"CONTOSO\jroe", false),
                new IdentityMatch("id-3", "John Roe", @"CONTOSO\jroe2", false),
            ],
        };

        await Should.ThrowAsync<RejectedException>(() => CreateAction.RunAsync(client, new IdentityResolver(identity, TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), Request("Task", assignee: "John Roe")));

        client.CreateCall.ShouldBeNull();
    }

    [Fact]
    public async Task RunAsync_UsesParentIterationPath()
    {
        var client = Seed();

        await CreateAction.RunAsync(client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), Request("Task"));

        client.CreateCall.ShouldNotBeNull().IterationPath.ShouldBe(ParentIterationPath);
    }

    [Theory]
    [InlineData("Feature", "Epic")]
    [InlineData("Product Backlog Item", "Feature")]
    [InlineData("Bug", "Feature")]
    [InlineData("Task", "Product Backlog Item")]
    [InlineData("Task", "Bug")]
    public async Task RunAsync_UsesParentAreaPath(string type, string parentType)
    {
        var client = Seed(parentType: parentType);

        await CreateAction.RunAsync(client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), Request(type));

        client.CreateCall.ShouldNotBeNull().AreaPath.ShouldBe(ParentAreaPath);
    }

    [Fact]
    public async Task RunAsync_DescriptionLink_BecomesRelatedRelation()
    {
        var client = Seed();

        var row = await CreateAction.RunAsync(
            client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), Request("Task", description: "See [the bug](#123)."));

        row.RelatedIds.ShouldBe([123]);
        client.CreateCall.ShouldNotBeNull().DescriptionHtml.ShouldNotBeNull().ShouldContain("_workitems/edit/123");
    }

    [Fact]
    public async Task RunAsync_DescriptionLink_FetchesOnce()
    {
        var client = Seed();

        await CreateAction.RunAsync(
            client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), Request("Task", description: "See [the bug](#123)."));

        client.Calls.Where(c => c.StartsWith("Fetch", StringComparison.Ordinal)).ShouldBe(["Fetch(123)"]);
    }

    [Fact]
    public async Task RunAsync_NoDescription_SendsNoDescription()
    {
        var client = Seed();

        var row = await CreateAction.RunAsync(client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), Request("Task"));

        client.CreateCall.ShouldNotBeNull().DescriptionHtml.ShouldBeNull();
        row.Description.ShouldBe(string.Empty);
    }

    [Fact]
    public async Task RunAsync_ReturnsTheViewRowOfTheCreatedItem()
    {
        var client = Seed();

        var row = await CreateAction.RunAsync(client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), Request("Task"));

        var created = row.ShouldNotBeNull();
        created.Id.ShouldBe(1000);
        created.Type.ShouldBe("Task");
        created.Title.ShouldBe("Write the importer");
        created.State.ShouldBe("New");
        created.ParentId.ShouldBe(ParentId);
        created.Children.ShouldBeNull();
    }

    [Fact]
    public async Task RunAsync_FeatureUnderEpic_CreatesUnassignedWithEpicIterationPath()
    {
        var client = Seed(parentType: "Epic");

        var row = await CreateAction.RunAsync(client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), Request("Feature"));

        row.Type.ShouldBe("Feature");
        var call = client.CreateCall.ShouldNotBeNull();
        call.Assignee.ShouldBeNull();
        call.IterationPath.ShouldBe(ParentIterationPath);
    }

    [Fact]
    public async Task RunAsync_FeatureUnderNonEpic_ThrowsAndCreatesNothing()
    {
        var client = Seed();

        var ex = await Should.ThrowAsync<RejectedException>(() => CreateAction.RunAsync(client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), Request("Feature")));

        ex.Message.ShouldContain("'Product Backlog Item'");
        client.CreateCall.ShouldBeNull();
    }

    [Fact]
    public async Task RunAsync_WithTags_SendsTags()
    {
        var client = Seed();

        await CreateAction.RunAsync(client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), Request("Task", tags: ["a", "b"]));

        client.CreateCall.ShouldNotBeNull().Tags.ShouldBe(["a", "b"]);
    }

    [Fact]
    public async Task RunAsync_WithTagsAndDescriptionLink_RowCarriesTags()
    {
        var client = Seed();

        var row = await CreateAction.RunAsync(
            client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), Request("Task", description: "See [the bug](#123).", tags: ["a", "b"]));

        var created = row.ShouldNotBeNull();
        created.Tags.ShouldBe(["a", "b"]);
        created.RelatedIds.ShouldBe([123]);
    }

    [Fact]
    public async Task RunAsync_NoTags_RowHasEmptyTags()
    {
        var client = Seed();

        var row = await CreateAction.RunAsync(client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), Request("Task"));

        row.Tags.ShouldBeEmpty();
    }

    [Fact]
    public async Task RunAsync_WithPredecessors_SendsLinksInTheCreatePatch()
    {
        var client = Seed();

        await CreateAction.RunAsync(client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), Request("Task", predecessors: [10, 11]));

        client.CreateCall.ShouldNotBeNull().Predecessors.ShouldBe([10, 11]);
    }

    [Fact]
    public async Task RunAsync_WithPredecessorsAndDescriptionLink_RowCarriesPredecessors()
    {
        var client = Seed();

        var row = await CreateAction.RunAsync(
            client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), Request("Task", description: "See [the bug](#123).", predecessors: [10, 11]));

        var created = row.ShouldNotBeNull();
        created.Predecessors.ShouldBe([10, 11]);
        created.RelatedIds.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task RunAsync_NoPredecessors_RowHasEmptyPredecessors()
    {
        var client = Seed();

        var row = await CreateAction.RunAsync(client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), Request("Task"));

        row.Predecessors.ShouldBeEmpty();
    }

    [Fact]
    public async Task RunAsync_LinkRejectedAfterCreate_NamesTheCreatedItem()
    {
        var client = Seed();
        var rejected = new RejectedException("Work item 123 cannot be linked.");
        client.AddRelation = (_, _) => throw rejected;

        var ex = await Should.ThrowAsync<RejectedException>(() => CreateAction.RunAsync(
            client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), Request("Task", description: "See [the bug](#123).")));

        ex.Message.ShouldBe("Created work item 1000, but linking it to 123 failed: Work item 123 cannot be linked.");
        ex.InnerException.ShouldBeSameAs(rejected);
    }

    [Fact]
    public async Task RunAsync_ReadBackUnavailable_NamesTheCreatedItemAndKeepsRetryAfter()
    {
        var client = Seed();
        var unavailable = new UnavailableException("The server is busy.", TimeSpan.FromSeconds(30));
        client.GetWorkItem = id =>
        {
            if (id == 1000)
            {
                throw unavailable;
            }
        };

        var ex = await Should.ThrowAsync<UnavailableException>(() => CreateAction.RunAsync(
            client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), Request("Task")));

        ex.Message.ShouldBe("Created work item 1000, but reading it failed: The server is busy.");
        ex.RetryAfter.ShouldBe(TimeSpan.FromSeconds(30));
        ex.InnerException.ShouldBeSameAs(unavailable);
    }

    [Fact]
    public async Task RunAsync_ReadBackDefect_NamesTheCreatedItem()
    {
        var client = Seed();
        var defect = new DefectException("Failed to deserialize work item response.");
        client.GetWorkItem = id =>
        {
            if (id == 1000)
            {
                throw defect;
            }
        };

        var ex = await Should.ThrowAsync<DefectException>(() => CreateAction.RunAsync(
            client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), Request("Task")));

        ex.Message.ShouldBe("Created work item 1000, but reading it failed: Failed to deserialize work item response.");
        ex.InnerException.ShouldBeSameAs(defect);
    }

    [Fact]
    public async Task RunAsync_LinkLookUpDefectAfterReadBack_NamesTheCreatedItem()
    {
        var client = Seed();
        var defect = new DefectException("Failed to deserialize work items batch response.");
        client.FetchException = defect;

        var ex = await Should.ThrowAsync<DefectException>(() => CreateAction.RunAsync(
            client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), Request("Task", description: UrlLinkDescription)));

        ex.Message.ShouldBe("Created work item 1000, but reading it failed: Failed to deserialize work items batch response.");
        ex.InnerException.ShouldBeSameAs(defect);
        client.Calls.ShouldBe(["GetWorkItem(10)", "CreateWorkItem", "GetWorkItem(1000)", "Fetch(456)"]);
    }

    [Fact]
    public async Task RunAsync_LinkLookUpUnavailableAfterReadBack_ReturnsTheRowWithTheFallbackLinkText()
    {
        var client = Seed();
        client.FetchException = new UnavailableException("The server is busy.");

        var row = await CreateAction.RunAsync(
            client, new IdentityResolver(new ScriptedIdentityClient(), TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), Request("Task", description: UrlLinkDescription));

        row.Id.ShouldBe(1000);
        row.Description.ShouldBe("See [#456](#456).");
    }

    [Fact]
    public async Task RunAsync_AssigneeIsAGroup_ThrowsAndCreatesNothing()
    {
        var client = Seed();
        var identity = new ScriptedIdentityClient { Search = (_, _) => [new IdentityMatch("id-3", @"[Fabrikam]\Contoso Platform", null, true)] };

        var ex = await Should.ThrowAsync<RejectedException>(() => CreateAction.RunAsync(client, new IdentityResolver(identity, TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), Request("Task", assignee: "Contoso Platform")));

        ex.Message.ShouldBe("--assignee 'Contoso Platform' matches only groups. Groups are not accepted; name a person.");
        client.CreateCall.ShouldBeNull();
    }

    [Fact]
    public async Task RunAsync_LinkToWorkItemZero_ThrowsBeforeAnyRequest()
    {
        var client = new FakeAzureDevOpsClient();
        var identity = new ScriptedIdentityClient();

        var ex = await Should.ThrowAsync<UsageException>(() => CreateAction.RunAsync(client, new IdentityResolver(identity, TestPersonCache.Create()), new RichText(Config, client, NullLogger<RichText>.Instance), Request("Task", description: "See [the bug](#0).")));

        ex.Message.ShouldBe("Work item link '[the bug](#0)' must name a positive ID.");
        client.Calls.ShouldBeEmpty();
        identity.Calls.ShouldBeEmpty();
    }

    private static WorkItemCreateRequest Request(
        string type,
        string? description = null,
        string? assignee = null,
        IReadOnlyList<string>? tags = null,
        IReadOnlyList<int>? predecessors = null) =>
        new(type, "Write the importer", ParentId, description, assignee, tags, predecessors);

    private static FakeAzureDevOpsClient Seed(string parentState = "Active", string parentType = "Product Backlog Item")
    {
        var client = new FakeAzureDevOpsClient();
        client.Add(new WorkItem
        {
            Id = ParentId,
            Type = parentType,
            Title = "The parent",
            State = parentState,
            AssignedToId = "other-user-id",
            IterationPath = ParentIterationPath,
            AreaPath = ParentAreaPath,
        });
        client.Add(new WorkItem
        {
            Id = 123,
            Type = "Bug",
            Title = "The bug",
            State = "Active",
            AssignedToId = string.Empty,
        });
        return client;
    }
}
