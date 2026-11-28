using System.CommandLine;
using Microsoft.Extensions.DependencyInjection;
using Quill.Core;
using Quill.Core.Actions.PullRequests;

namespace Quill.Cli.Commands.PullRequests;

internal static class ReplyCommand
{
    public static Command Create(IServiceProvider serviceProvider)
    {
        var prIdArg = new Argument<int>("pr-id") { Description = "The Azure DevOps pull request ID that holds the review thread" };
        var threadIdArg = new Argument<int>("thread-id") { Description = "The review thread ID, as `pr threads` prints it" };

        Validators.PositiveInteger(prIdArg, "pr-id");
        Validators.PositiveInteger(threadIdArg, "thread-id");

        var textFileOption = new Option<string>("--text-file")
        {
            Description = "Path to a markdown file with the reply. Pass - to read stdin.",
            Required = true,
        };

        Validators.NotEmpty(textFileOption, "--text-file");

        var command = new Command("reply", "Add a reply to a review thread and print the new comment as JSON")
        {
            prIdArg,
            threadIdArg,
            textFileOption,
        };

        command.SetAction((parseResult, cancellationToken) =>
        {
            var prId = parseResult.GetValue(prIdArg);
            var threadId = parseResult.GetValue(threadIdArg);
            var textFile = parseResult.GetValue(textFileOption)!;

            return CommandHelpers.RunAsync(
                async ct =>
                {
                    var text = await UserFile.ReadAllTextOrStdinAsync(textFile, ct);

                    return await ReplyAction.RunAsync(
                        serviceProvider.GetRequiredService<IAzureDevOpsPullRequestClient>(),
                        new PrReplyRequest(prId, threadId, text),
                        ct);
                },
                CommandHelpers.Context.PullRequestCommentResult,
                cancellationToken);
        });

        return command;
    }
}
