using Quill.Core.Models;

namespace Quill.Core.Actions.PullRequests;

public static class EditAction
{
    public static async Task<PullRequestEditResult> RunAsync(
        IAzureDevOpsPullRequestClient pullRequests,
        PrEditRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pullRequests);
        ArgumentNullException.ThrowIfNull(request);

        // The server stores a whitespace-only description as sent, and only an empty string clears the field.
        var description = request.Description is not null && string.IsNullOrWhiteSpace(request.Description)
            ? string.Empty
            : request.Description;

        var pullRequest = await pullRequests.GetByIdAsync(request.Id, cancellationToken);
        var edited = await pullRequests.EditAsync(
            request.Id,
            pullRequest.RepoName,
            new PullRequestEdit(request.Title, description),
            cancellationToken);

        return PullRequestViewResultBuilder.BuildEdited(edited);
    }
}
