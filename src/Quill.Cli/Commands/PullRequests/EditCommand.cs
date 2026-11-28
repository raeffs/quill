using System.CommandLine;
using Microsoft.Extensions.DependencyInjection;
using Quill.Core;
using Quill.Core.Actions.PullRequests;

namespace Quill.Cli.Commands.PullRequests;

internal static class EditCommand
{
    public static Command Create(IServiceProvider serviceProvider)
    {
        var prIdArg = new Argument<int>("pr-id") { Description = "The Azure DevOps pull request ID" };

        Validators.PositiveInteger(prIdArg, "pr-id");

        var titleOption = new Option<string?>("--title")
        {
            Description = "The new title. Omit it to leave the title alone.",
        };

        var descriptionFileOption = new Option<string?>("--description-file")
        {
            Description = "Path to a markdown file with the new description. Pass - to read stdin. An empty file clears the description. Omit the flag to leave the description alone.",
        };

        Validators.NotEmpty(titleOption, "--title");
        Validators.NotEmpty(descriptionFileOption, "--description-file");

        var command = new Command("edit", "Change the title or the description of a pull request and print the pull request as JSON")
        {
            prIdArg,
            titleOption,
            descriptionFileOption,
        };

        command.Validators.Add(result =>
        {
            if (result.GetResult(titleOption) is null && result.GetResult(descriptionFileOption) is null)
            {
                result.AddError("pr edit needs --title, --description-file or both.");
            }
        });

        command.SetAction((parseResult, cancellationToken) =>
        {
            var id = parseResult.GetValue(prIdArg);
            var title = parseResult.GetValue(titleOption);
            var descriptionFile = parseResult.GetValue(descriptionFileOption);

            return CommandHelpers.RunAsync(
                async ct =>
                {
                    var description = descriptionFile is null
                        ? null
                        : await UserFile.ReadAllTextOrStdinAsync(descriptionFile, ct);

                    return await EditAction.RunAsync(
                        serviceProvider.GetRequiredService<IAzureDevOpsPullRequestClient>(),
                        new PrEditRequest(id, title, description),
                        ct);
                },
                CommandHelpers.Context.PullRequestEditResult,
                cancellationToken);
        });

        return command;
    }
}
