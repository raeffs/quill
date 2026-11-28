using Quill.Core.Actions.PullRequests;
using Quill.Core.Models;
using Quill.Tests.Shared.Fakes;
using Shouldly;

namespace Quill.Core.Tests.Actions.PullRequests;

public class ViewActionTests
{
    [Fact]
    public async Task RunAsync_WithoutThreads_SendsNoThreadsRequest()
    {
        var (prs, workItems, identity) = Clients(workItemRefs: []);

        var row = await ViewAction.RunAsync(prs, workItems, new IdentityResolver(identity, TestPersonCache.Create()), 12, false, TestContext.Current.CancellationToken);

        row.Threads.ShouldBeNull();
        prs.Calls.ShouldBe(["GetById(12)", "GetWorkItemRefs(12,repo)"]);
    }

    [Fact]
    public async Task RunAsync_WithThreads_SendsTheThreadsRequest()
    {
        var (prs, workItems, identity) = Clients(workItemRefs: []);
        prs.GetThreads = (_, _) => [];

        var row = await ViewAction.RunAsync(prs, workItems, new IdentityResolver(identity, TestPersonCache.Create()), 12, true, TestContext.Current.CancellationToken);

        row.Threads.ShouldNotBeNull();
        prs.Calls.ShouldBe(["GetById(12)", "GetWorkItemRefs(12,repo)", "GetThreads(12,repo)"]);
    }

    [Fact]
    public async Task RunAsync_LinkedWorkItems_EmitsStubsForFailedAndUnreadableInRefOrder()
    {
        var (prs, workItems, identity) = Clients(workItemRefs: [201, 202, 203]);
        workItems.Add(WorkItem(201));
        workItems.BatchFailedIds.Add(202);

        var row = await ViewAction.RunAsync(prs, workItems, new IdentityResolver(identity, TestPersonCache.Create()), 12, false, TestContext.Current.CancellationToken);

        row.WorkItems.ShouldNotBeNull();
        row.WorkItems.Select(w => w.Id).ShouldBe([201, 202, 203]);
        row.WorkItems[0].Error.ShouldBeNull();
        row.WorkItems[1].Error.ShouldBe("batch-failed");
        row.WorkItems[2].Error.ShouldBe("unreadable");
    }

    [Theory]
    [InlineData("Maps each row to a Dictionary<string, T>.\n\n- [ ] Review `List<int>`\n")]
    [InlineData("See https://devops.example.com/COL/PROJ/_workitems/edit/42")]
    [InlineData("")]
    public async Task RunAsync_KeepsTheDescriptionAsTheServerSentIt(string description)
    {
        var (prs, workItems, identity) = Clients(workItemRefs: [], description);

        var row = await ViewAction.RunAsync(prs, workItems, new IdentityResolver(identity, TestPersonCache.Create()), 12, false, TestContext.Current.CancellationToken);

        row.Description.ShouldBe(description);
    }

    private static (ScriptedPullRequestClient Prs, FakeAzureDevOpsClient WorkItems, ScriptedIdentityClient Identity) Clients(int[] workItemRefs, string description = "") =>
        (
            new ScriptedPullRequestClient
            {
                GetById = id => PullRequest(id, description),
                GetWorkItemRefs = (_, _) => workItemRefs,
            },
            new FakeAzureDevOpsClient(),
            new ScriptedIdentityClient());

    private static PullRequest PullRequest(int id, string description) => new()
    {
        Id = id,
        Description = description,
        Title = "Add feature",
        AuthorDisplayName = "Jane Doe",
        Status = "active",
        IsDraft = false,
        RepoName = "repo",
        SourceBranch = "refs/heads/feature",
        TargetBranch = "refs/heads/main",
        CreatedDate = new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.Zero),
        Reviewers = [],
        WebUrl = "https://dev.example.com/Contoso/_git/repo/pullrequest/12",
    };

    private static WorkItem WorkItem(int id) => new()
    {
        Id = id,
        Type = "Task",
        Title = "Write the importer",
        State = "New",
        AssignedToId = string.Empty,
    };
}
