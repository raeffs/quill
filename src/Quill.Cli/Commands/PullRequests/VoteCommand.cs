using System.CommandLine;
using Microsoft.Extensions.DependencyInjection;
using Quill.Core;
using Quill.Core.Actions.PullRequests;

namespace Quill.Cli.Commands.PullRequests;

internal static class VoteCommand
{
    public static Command Create(IServiceProvider serviceProvider)
    {
        var prIdArg = new Argument<int>("pr-id") { Description = "The Azure DevOps pull request ID" };

        Validators.PositiveInteger(prIdArg, "pr-id");

        var votes = string.Join(", ", PullRequestVotes.All);
        var voteOption = new Option<string>("--vote")
        {
            Description = $"The vote to set for the authenticated user. One of: {votes}. noVote resets the vote.",
        };

        Validators.KnownVote(voteOption, "--vote");

        var command = new Command("vote", "Set the vote of the authenticated user on a pull request and print the vote the server stored as JSON")
        {
            prIdArg,
            voteOption,
        };

        command.Validators.Add(result =>
        {
            if (result.GetResult(voteOption) is null or { Tokens.Count: 0 })
            {
                result.AddError($"--vote is required and must be one of: {votes}.");
            }
        });

        command.SetAction((parseResult, cancellationToken) =>
        {
            var request = new PrVoteRequest(
                parseResult.GetValue(prIdArg),
                parseResult.GetValue(voteOption)!);

            return CommandHelpers.RunAsync(
                ct => VoteAction.RunAsync(
                    serviceProvider.GetRequiredService<IAzureDevOpsPullRequestClient>(),
                    serviceProvider.GetRequiredService<IdentityResolver>(),
                    request,
                    ct),
                CommandHelpers.Context.PullRequestVoteResult,
                cancellationToken);
        });

        return command;
    }
}
