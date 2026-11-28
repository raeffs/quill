using Quill.Core.Markdown;
using Quill.Core.Models;
using Quill.Core.Validation;

namespace Quill.Core.Actions.WorkItems;

public static class CreateAction
{
    public static async Task<ViewResult> RunAsync(
        IAzureDevOpsClient client, IdentityResolver people, RichText richText, WorkItemCreateRequest request)
    {
        RichText.RejectBadLinks(request.DescriptionMarkdown);

        var parent = await client.GetWorkItemAsync(request.ParentId);

        var validation = ParentValidator.ValidateType(request.Type, parent);
        if (!validation.IsValid)
        {
            throw new RejectedException(string.Join("; ", validation.Errors));
        }

        var assignee = request.Assignee is null
            ? null
            : await people.ResolveAsync("--assignee", request.Assignee, false, CancellationToken.None);

        string? descriptionHtml = null;
        List<int> linkIds = [];
        if (!string.IsNullOrEmpty(request.DescriptionMarkdown))
        {
            (var html, linkIds) = await richText.ToHtmlAsync(request.DescriptionMarkdown);
            descriptionHtml = string.IsNullOrEmpty(html) ? null : html;
        }

        var newId = await client.CreateWorkItemAsync(new WorkItemCreatePatch(
            request.Type,
            request.Title,
            request.ParentId,
            Assignee: assignee,
            DescriptionHtml: descriptionHtml,
            IterationPath: parent.IterationPath,
            AreaPath: parent.AreaPath,
            Tags: request.Tags,
            Predecessors: request.Predecessors));

        await LaterStep.RunAsync($"Created work item {newId}", "linking it", async () =>
        {
            foreach (var targetId in linkIds)
            {
                await client.AddRelationAsync(newId, targetId);
            }
        });

        // Read the item back so the row is what `wi view` would print: server state, rewritten link text.
        var (created, body) = await LaterStep.RunAsync($"Created work item {newId}", "reading it", async () =>
        {
            var workItem = await client.GetWorkItemAsync(newId);
            return (workItem, await richText.ToMarkdownAsync(workItem.Description));
        });

        return ViewResultBuilder.Build(created, body, children: null);
    }
}
