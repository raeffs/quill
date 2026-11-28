namespace Quill.Core;

public static class CreatedWorkItem
{
    public static async Task LinkAsync(IAzureDevOpsClient client, int id, IReadOnlyList<int> targetIds)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(targetIds);

        for (var index = 0; index < targetIds.Count; index++)
        {
            var targetId = targetIds[index];
            var notLinked = string.Join(", ", targetIds.Skip(index));

            await LaterStep.RunAsync(
                $"Created work item {id}",
                $"linking it to {notLinked}",
                () => client.AddRelationAsync(id, targetId));
        }
    }
}
