using Quill.Core.Markdown;
using Quill.Core.Models;
using Quill.Core.Validation;

namespace Quill.Core.Actions.Backlog;

public static class CreateAction
{
    public static async Task<CreateResult> RunAsync(
        IAzureDevOpsClient client,
        IdentityResolver people,
        RichText richText,
        string fileContent,
        string? assignee,
        Func<string, Task> saveFile)
    {
        ArgumentNullException.ThrowIfNull(saveFile);

        var parsed = FrontmatterParser.Parse(fileContent);

        if (parsed.Id != 0)
        {
            throw new UsageException("Work item id must be 0 for creation.");
        }

        if (string.IsNullOrWhiteSpace(parsed.Title))
        {
            throw new UsageException("Frontmatter must contain a non-empty 'title' field.");
        }

        if (string.IsNullOrWhiteSpace(parsed.Type))
        {
            throw new UsageException("Frontmatter must contain a 'type' field.");
        }

        var type = WorkItemHierarchy.CanonicalChildType(parsed.Type)
            ?? throw new UsageException($"Type must be one of: {string.Join(", ", WorkItemHierarchy.ChildTypes)}.");

        if (parsed.ParentId is null or < 1)
        {
            throw new UsageException("Frontmatter must contain a positive 'parentId' field.");
        }

        RichText.RejectBadLinks(parsed.Body);

        var parentWorkItem = await client.GetWorkItemAsync(parsed.ParentId.Value);
        var currentUser = await people.MeAsync();

        var validation = ParentValidator.Validate(type, parentWorkItem, currentUser.Id);
        if (!validation.IsValid)
        {
            throw new RejectedException(string.Join("; ", validation.Errors));
        }

        var person = await people.ResolveAsync("--assignee", assignee ?? "@me", false, CancellationToken.None);

        var (descriptionHtml, linkIds) = await richText.ToHtmlAsync(parsed.Body);

        var newId = await client.CreateWorkItemAsync(new WorkItemCreatePatch(
            type,
            parsed.Title,
            parsed.ParentId.Value,
            Assignee: person,
            DescriptionHtml: string.IsNullOrEmpty(descriptionHtml) ? null : descriptionHtml,
            IterationPath: parentWorkItem.IterationPath,
            AreaPath: parentWorkItem.AreaPath,
            Tags: parsed.Tags,
            Predecessors: parsed.Predecessors));

        var updatedContent = FrontmatterParser.Write(
            id: newId,
            type: type,
            title: parsed.Title,
            state: "New",
            body: parsed.Body.TrimEnd(),
            parentId: parsed.ParentId,
            tags: parsed.Tags ?? [],
            predecessors: parsed.Predecessors ?? []);

        await LaterStep.RunAsync($"Created work item {newId}", "writing the file", () => saveFile(updatedContent));

        await LaterStep.RunAsync($"Created work item {newId}", "linking it", async () =>
        {
            foreach (var targetId in linkIds)
            {
                await client.AddRelationAsync(newId, targetId);
            }
        });

        return new CreateResult { Id = newId, Title = parsed.Title };
    }
}
