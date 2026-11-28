using System.CommandLine;
using System.CommandLine.Parsing;
using Quill.Cli.Commands.Backlog;
using Quill.Cli.Commands.Pipelines;
using Quill.Cli.Commands.PullRequests;
using Quill.Cli.Commands.WorkItems;

namespace Quill.Cli;

internal static class CliHost
{
    private const int CancelledExitCode = 130;

    // Response-file expansion treats any argument starting with `@` as a file path,
    // which swallows valid values like `--assignee @me`. Disable it globally.
    public static ParserConfiguration ParserConfiguration { get; } = new()
    {
        ResponseFileTokenReplacer = null,
    };

    public static RootCommand BuildRootCommand(IServiceProvider serviceProvider)
    {
        var rootCommand = new RootCommand("Quill — Azure DevOps Server CLI for coding agents");

        rootCommand.Subcommands.Add(BacklogCommand.Create(serviceProvider));
        rootCommand.Subcommands.Add(WorkItemCommand.Create(serviceProvider));
        rootCommand.Subcommands.Add(PrCommand.Create(serviceProvider));
        rootCommand.Subcommands.Add(PipelineCommand.Create(serviceProvider));

        return rootCommand;
    }

    public static ParseResult Parse(string[] args, IServiceProvider serviceProvider)
    {
        return BuildRootCommand(serviceProvider).Parse(args, ParserConfiguration);
    }

    public static Task<int> InvokeAsync(string[] args, IServiceProvider serviceProvider) =>
        InvokeRootAsync(BuildRootCommand(serviceProvider), args, CancellationToken.None);

    internal static async Task<int> InvokeRootAsync(RootCommand rootCommand, string[] args, CancellationToken cancellationToken)
    {
        var parseResult = rootCommand.Parse(args, ParserConfiguration);

        // The library's own handler turns every exception that leaves an action into 1, the Rejected code.
        // With it off, a cancellation and a defect outside the frame each get their own code here.
        // The library still reports a parse failure as 1. Quill reports every usage error as 3.
        // A command that ran and failed reports through Environment.ExitCode, which InvokeAsync does not read.
        var configuration = new InvocationConfiguration { EnableDefaultExceptionHandler = false };
        int invokeExitCode;
        try
        {
            invokeExitCode = await parseResult.InvokeAsync(configuration, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return CancelledExitCode;
        }
#pragma warning disable CA1031 // An exception outside the frame is a Defect like one inside it
        catch (Exception ex)
        {
            CommandHelpers.HandleError(ex);
            return Environment.ExitCode;
        }
#pragma warning restore CA1031

        if (parseResult.Errors.Count > 0)
        {
            return 3;
        }

        return invokeExitCode != 0 ? invokeExitCode : Environment.ExitCode;
    }
}
