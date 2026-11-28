using Quill.Core.Models;

namespace Quill.Core;

public static class ReviewThreadRenderer
{
    public static IReadOnlyList<PullRequestThreadResult> Render(IEnumerable<PullRequestThread> threads)
    {
        var results = new List<PullRequestThreadResult>();
        foreach (var thread in threads)
        {
            var comments = thread.Comments.Select(PullRequestThreadResultBuilder.BuildComment).ToList();
            results.Add(PullRequestThreadResultBuilder.Build(thread, comments));
        }

        return results;
    }
}
