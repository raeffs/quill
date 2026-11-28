using Quill.Core.Models;
using Shouldly;

namespace Quill.Core.Tests;

public class CreatedWorkItemTests
{
    [Fact]
    public async Task LinkAsync_NoTargets_SendsNoRequest()
    {
        var client = Seed();

        await CreatedWorkItem.LinkAsync(client, 7, []);

        client.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task LinkAsync_AllSucceed_LinksEachTargetInOrder()
    {
        var client = Seed();

        await CreatedWorkItem.LinkAsync(client, 7, [123, 456]);

        client.Calls.ShouldBe(["AddRelation(7,123)", "AddRelation(7,456)"]);
    }

    [Fact]
    public async Task LinkAsync_FirstOfTwoFails_NamesBothAndStops()
    {
        var client = Seed();
        var rejected = new RejectedException("Work item 123 cannot be linked.");
        client.AddRelation = (_, _) => throw rejected;

        var ex = await Should.ThrowAsync<RejectedException>(() => CreatedWorkItem.LinkAsync(client, 7, [123, 456]));

        ex.Message.ShouldBe("Created work item 7, but linking it to 123, 456 failed: Work item 123 cannot be linked.");
        ex.InnerException.ShouldBeSameAs(rejected);
        client.Calls.ShouldBe(["AddRelation(7,123)"]);
    }

    [Fact]
    public async Task LinkAsync_SecondOfTwoFails_NamesOnlyTheSecond()
    {
        var client = Seed();
        client.AddRelation = (_, targetId) =>
        {
            if (targetId == 456)
            {
                throw new RejectedException("Work item 456 cannot be linked.");
            }
        };

        var ex = await Should.ThrowAsync<RejectedException>(() => CreatedWorkItem.LinkAsync(client, 7, [123, 456]));

        ex.Message.ShouldBe("Created work item 7, but linking it to 456 failed: Work item 456 cannot be linked.");
    }

    [Fact]
    public async Task LinkAsync_Unavailable_KeepsTheModeAndEndsWithTheCause()
    {
        var client = Seed();
        client.AddRelation = (_, _) => throw new UnavailableException("The server answered 503. Retry after 5 seconds.");

        var ex = await Should.ThrowAsync<UnavailableException>(() => CreatedWorkItem.LinkAsync(client, 7, [123]));

        ex.Message.ShouldBe("Created work item 7, but linking it to 123 failed: The server answered 503. Retry after 5 seconds.");
    }

    private static FakeAzureDevOpsClient Seed()
    {
        var client = new FakeAzureDevOpsClient();
        client.Add(new WorkItem
        {
            Id = 7,
            Type = "Task",
            Title = "T",
            State = "New",
            AssignedToId = string.Empty,
            AssignedToDisplayName = string.Empty,
            Description = string.Empty,
            IterationPath = string.Empty,
        });
        return client;
    }
}
