using System.CommandLine;

namespace Quill.Cli.Commands.PullRequests;

internal static class PrCommand
{
    public static Command Create(IServiceProvider serviceProvider)
    {
        var command = new Command("pr", "Pull request commands")
        {
            ChecksCommand.Create(serviceProvider),
            CreateCommand.Create(serviceProvider),
            EditCommand.Create(serviceProvider),
            ListCommand.Create(serviceProvider),
            ReplyCommand.Create(serviceProvider),
            ResolveCommand.Create(serviceProvider),
            RevisionsCommand.Create(serviceProvider),
            ThreadsCommand.Create(serviceProvider),
            ViewCommand.Create(serviceProvider),
            VoteCommand.Create(serviceProvider),
        };

        return command;
    }
}
