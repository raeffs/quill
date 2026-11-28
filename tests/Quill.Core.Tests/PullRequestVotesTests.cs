using Shouldly;

namespace Quill.Core.Tests;

public class PullRequestVotesTests
{
    [Fact]
    public void All_HoldsTheFiveNamesInOrder()
    {
        PullRequestVotes.All.ShouldBe(["approved", "approvedWithSuggestions", "waitingForAuthor", "rejected", "noVote"]);
    }

    [Theory]
    [InlineData("approved", 10)]
    [InlineData("approvedWithSuggestions", 5)]
    [InlineData("waitingForAuthor", -5)]
    [InlineData("rejected", -10)]
    [InlineData("noVote", 0)]
    public void Number_IsTheInverseOfName(string name, int number)
    {
        PullRequestVotes.Number(name).ShouldBe(number);
        PullRequestVotes.Name(PullRequestVotes.Number(name)).ShouldBe(name);
    }

    [Fact]
    public void Number_CoversEachKnownName()
    {
        foreach (var name in PullRequestVotes.All)
        {
            PullRequestVotes.IsKnown(name).ShouldBeTrue();
            PullRequestVotes.Name(PullRequestVotes.Number(name)).ShouldBe(name);
        }
    }

    [Theory]
    [InlineData("Approved")]
    [InlineData("10")]
    [InlineData("reset")]
    [InlineData("")]
    [InlineData("novote")]
    public void IsKnown_RefusesOtherSpellings(string value)
    {
        PullRequestVotes.IsKnown(value).ShouldBeFalse();
    }

    [Fact]
    public void Number_UnknownName_Throws()
    {
        Should.Throw<ArgumentException>(() => PullRequestVotes.Number("Approved"));
    }
}
