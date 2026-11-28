using System.CommandLine;
using Microsoft.Extensions.DependencyInjection;
using Quill.Core;
using Quill.Core.Actions.PullRequests;

namespace Quill.Cli.Commands.PullRequests;

internal static class ResolveCommand
{
    public static Command Create(IServiceProvider serviceProvider)
    {
        var prIdArg = new Argument<int>("pr-id") { Description = "The Azure DevOps pull request ID that holds the review thread" };
        var threadIdArg = new Argument<int>("thread-id") { Description = "The review thread ID, as `pr threads` prints it" };

        Validators.PositiveInteger(prIdArg, "pr-id");
        Validators.PositiveInteger(threadIdArg, "thread-id");

        var statuses = string.Join(", ", ThreadStatus.All);
        var statusOption = new Option<string>("--status")
        {
            Description = $"The thread status to set. One of: {statuses}. active reopens the thread.",
        };

        Validators.KnownThreadStatus(statusOption, "--status");

        var command = new Command("resolve", "Set the status of a review thread and print the status the server stored as JSON")
        {
            prIdArg,
            threadIdArg,
            statusOption,
        };

        command.Validators.Add(result =>
        {
            if (result.GetResult(statusOption) is null or { Tokens.Count: 0 })
            {
                result.AddError($"--status is required and must be one of: {statuses}.");
            }
        });

        command.SetAction((parseResult, cancellationToken) =>
        {
            var request = new PrResolveRequest(
                parseResult.GetValue(prIdArg),
                parseResult.GetValue(threadIdArg),
                parseResult.GetValue(statusOption)!);

            return CommandHelpers.RunAsync(
                ct => ResolveAction.RunAsync(
                    serviceProvider.GetRequiredService<IAzureDevOpsPullRequestClient>(),
                    request,
                    ct),
                CommandHelpers.Context.PullRequestThreadStatusResult,
                cancellationToken);
        });

        return command;
    }
}
