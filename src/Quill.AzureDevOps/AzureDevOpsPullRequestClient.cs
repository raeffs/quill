using System.Globalization;
using System.Text.Json;
using Quill.AzureDevOps.Dto;
using Quill.Core;
using Quill.Core.Models;

namespace Quill.AzureDevOps;

public class AzureDevOpsPullRequestClient(AzureDevOpsServer server) : IAzureDevOpsPullRequestClient
{
    private const string RefsHeadsPrefix = "refs/heads/";
    private const string CodeReviewThreadTypeKey = "CodeReviewThreadType";
    private const string UnknownThreadTypeKey = "CommentThreadNotFoundException";
    private const int ThreadRootCommentId = 1;
    private const int TextCommentType = 1;

    // Azure DevOps writes this on an end offset to mean "to the end of the line"
    private const int EndOfLineOffset = 2147483647;

    private readonly Dictionary<string, IReadOnlyList<PullRequestIterationResponse>> _iterationsByPullRequest =
        new(StringComparer.Ordinal);

    public async Task<IReadOnlyList<PullRequest>> ListAsync(
        PullRequestListQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentException.ThrowIfNullOrWhiteSpace(query.Status, nameof(query));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(query.Top, nameof(query));

        if (query.Skip is { } skip)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(skip, nameof(query));
        }

        var baseUrl = string.IsNullOrEmpty(query.Repo)
            ? "_apis/git/pullrequests"
            : $"_apis/git/repositories/{Uri.EscapeDataString(query.Repo)}/pullrequests";

        var parameters = new List<string>
        {
            $"searchCriteria.status={Uri.EscapeDataString(query.Status)}",
            $"$top={query.Top.ToString(CultureInfo.InvariantCulture)}",
        };

        if (!string.IsNullOrEmpty(query.CreatorId))
        {
            parameters.Add($"searchCriteria.creatorId={Uri.EscapeDataString(query.CreatorId)}");
        }

        if (!string.IsNullOrEmpty(query.ReviewerId))
        {
            parameters.Add($"searchCriteria.reviewerId={Uri.EscapeDataString(query.ReviewerId)}");
        }

        if (!string.IsNullOrEmpty(query.SourceBranch))
        {
            parameters.Add($"searchCriteria.sourceRefName={Uri.EscapeDataString(RefNames.FromBranch(query.SourceBranch))}");
        }

        if (!string.IsNullOrEmpty(query.TargetBranch))
        {
            parameters.Add($"searchCriteria.targetRefName={Uri.EscapeDataString(RefNames.FromBranch(query.TargetBranch))}");
        }

        if (query.Skip is { } skipValue)
        {
            parameters.Add($"$skip={skipValue.ToString(CultureInfo.InvariantCulture)}");
        }

        var request = ServerRequest.Get(ServerScope.Project, $"{baseUrl}?{string.Join('&', parameters)}");
        var dto = await server.ReadAsync(request, AzureDevOpsJsonContext.Default.PullRequestListResponse, cancellationToken);

        var results = new List<PullRequest>(dto.Value.Count);
        foreach (var item in dto.Value)
        {
            results.Add(MapToPullRequest(item));
        }

        return results;
    }

    public async Task<PullRequest> GetByIdAsync(int prId, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(prId);

        var request = ServerRequest.Get(ServerScope.Project, $"_apis/git/pullrequests/{prId.ToString(CultureInfo.InvariantCulture)}");
        var dto = await server.ReadAsync(request, AzureDevOpsJsonContext.Default.PullRequestItemResponse, cancellationToken);

        return MapToPullRequest(dto);
    }

    public async Task<IReadOnlyList<PolicyEvaluation>> GetPolicyEvaluationsAsync(
        string projectId,
        int codeReviewId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(codeReviewId);

        var artifactId = $"vstfs:///CodeReview/CodeReviewId/{projectId}/{codeReviewId.ToString(CultureInfo.InvariantCulture)}";
        var request = ServerRequest.Get(ServerScope.Project, $"_apis/policy/evaluations?artifactId={artifactId}");
        var dto = await server.ReadAsync(request, AzureDevOpsJsonContext.Default.PolicyEvaluationListResponse, cancellationToken);

        var results = new List<PolicyEvaluation>(dto.Value.Count);
        foreach (var item in dto.Value)
        {
            results.Add(new PolicyEvaluation
            {
                Name = item.Configuration?.Type?.DisplayName ?? string.Empty,
                IsBlocking = item.Configuration?.IsBlocking ?? false,
                Status = item.Status,
                StartedDate = item.StartedDate,
                CompletedDate = item.CompletedDate,
                Context = item.Context.ValueKind == JsonValueKind.Undefined ? null : item.Context.Clone(),
            });
        }

        return results;
    }

    public async Task<IReadOnlyList<PullRequestThread>> GetThreadsAsync(
        int prId,
        string repo,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(prId);
        ArgumentException.ThrowIfNullOrWhiteSpace(repo);

        var iterations = await GetIterationsAsync(prId, repo, cancellationToken);
        var latestIteration = LatestIteration(iterations)?.Id;

        // Both parameters are required. `$iteration` alone is ignored, and `$baseIteration=0`
        // normalises to the whole-pull-request diff, which is what re-tracks the anchors. An empty
        // pull request has no iteration to scope to, so it falls back to the plain call.
        var scope = latestIteration is { } n
            ? $"?$iteration={n.ToString(CultureInfo.InvariantCulture)}&$baseIteration=0"
            : string.Empty;
        var request = ServerRequest.Get(ServerScope.Project, $"{PullRequestRoot(prId, repo)}/threads{scope}");
        var dto = await server.ReadAsync(request, AzureDevOpsJsonContext.Default.PullRequestThreadsResponse, cancellationToken);

        var results = new List<PullRequestThread>(dto.Value.Count);
        foreach (var thread in dto.Value)
        {
            if (thread.IsDeleted)
            {
                continue;
            }

            if (IsSystemThread(thread.Properties))
            {
                continue;
            }

            var comments = thread.Comments ?? Array.Empty<PullRequestThreadCommentResponse>();
            var liveComments = new List<PullRequestComment>(comments.Count);
            foreach (var c in comments)
            {
                if (c.IsDeleted || c.Content is null)
                {
                    continue;
                }

                liveComments.Add(ToComment(c, c.Content));
            }

            if (liveComments.Count == 0)
            {
                continue;
            }

            liveComments.Sort((a, b) => a.CreatedDate.CompareTo(b.CreatedDate));

            var position = ResolveThreadPosition(thread, latestIteration);

            results.Add(new PullRequestThread
            {
                Id = thread.Id,
                Status = thread.Status ?? string.Empty,
                PublishedDate = thread.PublishedDate,
                LastUpdatedDate = thread.LastUpdatedDate ?? thread.PublishedDate,
                FilePath = position.FilePath,
                Side = position.Side,
                StartLine = position.StartLine,
                EndLine = position.EndLine,
                PositionState = position.State,
                OrigFilePath = position.OrigFilePath,
                OrigStartLine = position.OrigStartLine,
                OrigEndLine = position.OrigEndLine,
                OrigStartColumn = position.OrigStartColumn,
                OrigEndColumn = position.OrigEndColumn,
                Comments = liveComments,
            });
        }

        results.Sort((a, b) => b.PublishedDate.CompareTo(a.PublishedDate));
        return results;
    }

    public async Task<IReadOnlyList<PullRequestRevision>> GetRevisionsAsync(
        int prId,
        string repo,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(prId);
        ArgumentException.ThrowIfNullOrWhiteSpace(repo);

        var iterations = await GetIterationsAsync(prId, repo, cancellationToken);

        var results = new List<PullRequestRevision>(iterations.Count);
        foreach (var iteration in iterations)
        {
            results.Add(new PullRequestRevision
            {
                Id = iteration.Id,
                CreatedDate = iteration.CreatedDate,
                Author = string.IsNullOrEmpty(iteration.Author?.DisplayName) ? null : iteration.Author.DisplayName,
                SourceCommit = ToCommitId(iteration.SourceRefCommit),
                TargetCommit = ToCommitId(iteration.TargetRefCommit),
                CommonCommit = ToCommitId(iteration.CommonRefCommit),
            });
        }

        results.Sort((a, b) => b.Id.CompareTo(a.Id));
        return results;
    }

    public async Task<IReadOnlyList<int>> GetWorkItemRefsAsync(
        int prId,
        string repo,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(prId);
        ArgumentException.ThrowIfNullOrWhiteSpace(repo);

        var request = ServerRequest.Get(ServerScope.Project, $"{PullRequestRoot(prId, repo)}/workitems");
        var dto = await server.ReadAsync(request, AzureDevOpsJsonContext.Default.PullRequestWorkItemRefsResponse, cancellationToken);

        var ids = new List<int>(dto.Value.Count);
        foreach (var item in dto.Value)
        {
            if (int.TryParse(item.Id, CultureInfo.InvariantCulture, out var parsed))
            {
                ids.Add(parsed);
            }
        }

        return ids;
    }

    public async Task<PullRequest> CreateAsync(
        PullRequestCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Repo, nameof(request));
        ArgumentException.ThrowIfNullOrWhiteSpace(request.SourceBranch, nameof(request));
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Title, nameof(request));

        var targetRefName = string.IsNullOrWhiteSpace(request.TargetBranch)
            ? await GetDefaultBranchAsync(request.Repo, cancellationToken)
            : RefNames.FromBranch(request.TargetBranch);

        var workItemRefs = new List<CreatePullRequestWorkItemRef>(request.WorkItemIds.Count);
        foreach (var id in request.WorkItemIds)
        {
            workItemRefs.Add(new CreatePullRequestWorkItemRef { Id = id.ToString(CultureInfo.InvariantCulture) });
        }

        var body = new CreatePullRequestBody
        {
            SourceRefName = RefNames.FromBranch(request.SourceBranch),
            TargetRefName = targetRefName,
            Title = request.Title,
            IsDraft = true,
            Description = string.IsNullOrEmpty(request.Description) ? null : request.Description,
            WorkItemRefs = workItemRefs.Count == 0 ? null : workItemRefs,
        };

        var createRequest = ServerRequest.Post(
            ServerScope.Project,
            $"_apis/git/repositories/{Uri.EscapeDataString(request.Repo)}/pullrequests?supportsIterations=true",
            body,
            AzureDevOpsJsonContext.Default.CreatePullRequestBody);
        var dto = await server.ReadAsync(createRequest, AzureDevOpsJsonContext.Default.PullRequestItemResponse, cancellationToken);

        return MapToPullRequest(dto);
    }

    public async Task<PullRequest> EditAsync(
        int prId,
        string repo,
        PullRequestEdit edit,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(prId);
        ArgumentException.ThrowIfNullOrWhiteSpace(repo);
        ArgumentNullException.ThrowIfNull(edit);

        if (edit.Title is null && edit.Description is null)
        {
            throw new ArgumentException("An edit must name the title, the description or both.", nameof(edit));
        }

        var request = ServerRequest.Patch(
            ServerScope.Project,
            PullRequestRoot(prId, repo),
            new EditPullRequestBody { Title = edit.Title, Description = edit.Description },
            AzureDevOpsJsonContext.Default.EditPullRequestBody);
        var dto = await server.ReadAsync(request, AzureDevOpsJsonContext.Default.PullRequestItemResponse, cancellationToken);

        return MapToPullRequest(dto);
    }

    public async Task<PullRequestComment> ReplyAsync(
        int prId,
        string repo,
        int threadId,
        string content,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(prId);
        ArgumentException.ThrowIfNullOrWhiteSpace(repo);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(threadId);
        ArgumentException.ThrowIfNullOrWhiteSpace(content);

        var body = new CreateThreadCommentBody
        {
            Content = content,
            ParentCommentId = ThreadRootCommentId,
            CommentType = TextCommentType,
        };

        var request = ServerRequest.Post(
            ServerScope.Project,
            $"{PullRequestRoot(prId, repo)}/threads/{threadId.ToString(CultureInfo.InvariantCulture)}/comments",
            body,
            AzureDevOpsJsonContext.Default.CreateThreadCommentBody) with
        { RejectedWhen = IsUnknownThread };
        var dto = await server.ReadAsync(request, AzureDevOpsJsonContext.Default.PullRequestThreadCommentResponse, cancellationToken);

        return ToComment(dto, dto.Content ?? content);
    }

    public async Task<PullRequestThreadStatusChange> SetThreadStatusAsync(
        int prId,
        string repo,
        int threadId,
        string status,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(prId);
        ArgumentException.ThrowIfNullOrWhiteSpace(repo);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(threadId);
        ArgumentException.ThrowIfNullOrWhiteSpace(status);

        var thread = threadId.ToString(CultureInfo.InvariantCulture);
        var request = ServerRequest.Patch(
            ServerScope.Project,
            $"{PullRequestRoot(prId, repo)}/threads/{thread}",
            new UpdateThreadStatusBody { Status = status },
            AzureDevOpsJsonContext.Default.UpdateThreadStatusBody);

        // The server answers an unknown thread with 200 and `null`.
        var dto = await server.ReadOrNothingAsync(request, AzureDevOpsJsonContext.Default.PullRequestThreadResponse, cancellationToken)
            ?? throw new RejectedException($"The server found no review thread with ID {thread}.");

        return new PullRequestThreadStatusChange(
            dto.Id,
            dto.Status ?? string.Empty,
            dto.LastUpdatedDate ?? dto.PublishedDate);
    }

    public async Task<PullRequestReviewer> SetVoteAsync(
        int prId,
        string repo,
        string reviewerId,
        PullRequestVoteChange change,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(prId);
        ArgumentException.ThrowIfNullOrWhiteSpace(repo);
        ArgumentException.ThrowIfNullOrWhiteSpace(reviewerId);
        ArgumentNullException.ThrowIfNull(change);

        var request = ServerRequest.Put(
            ServerScope.Project,
            $"{PullRequestRoot(prId, repo)}/reviewers/{Uri.EscapeDataString(reviewerId)}",
            new SetVoteBody
            {
                Vote = change.Vote,
                IsReapprove = change.IsReapprove ? true : null,
                IsRequired = change.KeepRequired ? true : null,
            },
            AzureDevOpsJsonContext.Default.SetVoteBody);
        var dto = await server.ReadAsync(request, AzureDevOpsJsonContext.Default.PullRequestReviewerResponse, cancellationToken);

        return ToReviewer(dto);
    }

    // The server reports an unknown thread as a 500.
    private static bool IsUnknownThread(ServerError error) =>
        error.Status == 500
        && string.Equals(error.TypeKey, UnknownThreadTypeKey, StringComparison.Ordinal);

    private static PullRequestComment ToComment(PullRequestThreadCommentResponse dto, string content)
    {
        var modified = dto.LastContentUpdatedDate is { } m && m != dto.PublishedDate ? (DateTimeOffset?)m : null;
        return new PullRequestComment
        {
            Id = dto.Id,
            Author = string.IsNullOrEmpty(dto.Author?.DisplayName) ? null : dto.Author.DisplayName,
            CreatedDate = dto.PublishedDate,
            ModifiedDate = modified,
            LastUpdatedDate = dto.LastUpdatedDate ?? dto.PublishedDate,
            UsersLiked = ToDisplayNames(dto.UsersLiked),
            Content = content,
        };
    }

    private async Task<string> GetDefaultBranchAsync(string repo, CancellationToken cancellationToken)
    {
        var request = ServerRequest.Get(ServerScope.Project, $"_apis/git/repositories/{Uri.EscapeDataString(repo)}");
        var dto = await server.ReadAsync(request, AzureDevOpsJsonContext.Default.GitRepositoryResponse, cancellationToken);

        return string.IsNullOrEmpty(dto.DefaultBranch)
            ? throw new RejectedException(
                $"Repository '{repo}' has no default branch. Pass --target-branch.")
            : dto.DefaultBranch;
    }

    private static string StripLeadingSlash(string path)
    {
        return path.StartsWith('/') ? path[1..] : path;
    }

    private static bool IsSystemThread(JsonElement? properties)
    {
        if (properties is null || properties.Value.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        return properties.Value.TryGetProperty(CodeReviewThreadTypeKey, out _);
    }

    private static PullRequestReviewer ToReviewer(PullRequestReviewerResponse dto) => new()
    {
        Id = dto.Id,
        DisplayName = dto.DisplayName,
        Vote = dto.Vote,
        IsRequired = dto.IsRequired,
        IsContainer = dto.IsContainer,
    };

    private static string PullRequestRoot(int prId, string repo) =>
        $"_apis/git/repositories/{Uri.EscapeDataString(repo)}/pullRequests/{prId.ToString(CultureInfo.InvariantCulture)}";

    private async Task<IReadOnlyList<PullRequestIterationResponse>> GetIterationsAsync(
        int prId,
        string repo,
        CancellationToken cancellationToken)
    {
        var key = $"{prId.ToString(CultureInfo.InvariantCulture)}/{repo}";
        if (_iterationsByPullRequest.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var request = ServerRequest.Get(ServerScope.Project, $"{PullRequestRoot(prId, repo)}/iterations");
        var dto = await server.ReadAsync(request, AzureDevOpsJsonContext.Default.PullRequestIterationsResponse, cancellationToken);

        _iterationsByPullRequest[key] = dto.Value;
        return dto.Value;
    }

    private static PullRequestIterationResponse? LatestIteration(IReadOnlyList<PullRequestIterationResponse> iterations)
    {
        PullRequestIterationResponse? latest = null;
        foreach (var iteration in iterations)
        {
            if (latest is null || iteration.Id > latest.Id)
            {
                latest = iteration;
            }
        }

        return latest;
    }

    private static ThreadPosition ResolveThreadPosition(PullRequestThreadResponse thread, int? latestIteration)
    {
        var context = thread.ThreadContext;
        if (context is null || string.IsNullOrEmpty(context.FilePath))
        {
            return new ThreadPosition();
        }

        var filePath = StripLeadingSlash(context.FilePath);
        var (side, start, end) = ResolveAnchor(context);

        // Azure DevOps re-tracks the anchor and moves the reviewer's own position into the tracking
        // criteria. Without them, the two positions are the same one.
        var criteria = thread.PullRequestThreadContext?.TrackingCriteria;
        var (trackedStart, trackedEnd) = ResolveTrackingAnchor(criteria);
        var origStart = trackedStart ?? start;
        var origEnd = trackedEnd ?? end;

        var origFilePath = criteria?.OrigFilePath is { Length: > 0 } tracked
            ? StripLeadingSlash(tracked)
            : null;

        return new ThreadPosition
        {
            FilePath = filePath,
            Side = side,
            StartLine = start?.Line,
            EndLine = end?.Line,
            State = DerivePositionState(thread.PullRequestThreadContext, latestIteration, trackedStart, trackedEnd),
            OrigFilePath = string.Equals(origFilePath, filePath, StringComparison.Ordinal) ? null : origFilePath,
            OrigStartLine = origStart?.Line,
            OrigEndLine = origEnd?.Line,
            OrigStartColumn = ToColumn(origStart?.Offset),
            OrigEndColumn = ToColumn(origEnd?.Offset),
        };
    }

    private static (string? Side, PullRequestFilePosition? Start, PullRequestFilePosition? End) ResolveAnchor(
        PullRequestThreadContextResponse context)
    {
        if (context.RightFileStart is { } rs)
        {
            return ("right", rs, context.RightFileEnd ?? rs);
        }

        if (context.LeftFileStart is { } ls)
        {
            return ("left", ls, context.LeftFileEnd ?? ls);
        }

        return (null, null, null);
    }

    private static (PullRequestFilePosition? Start, PullRequestFilePosition? End) ResolveTrackingAnchor(
        PullRequestTrackingCriteriaResponse? criteria)
    {
        if (criteria?.OrigRightFileStart is { } rs)
        {
            return (rs, criteria.OrigRightFileEnd ?? rs);
        }

        if (criteria?.OrigLeftFileStart is { } ls)
        {
            return (ls, criteria.OrigLeftFileEnd ?? ls);
        }

        return (null, null);
    }

    private static string DerivePositionState(
        PullRequestIterationThreadContextResponse? context,
        int? latestIteration,
        PullRequestFilePosition? trackedStart,
        PullRequestFilePosition? trackedEnd)
    {
        // The reviewer commented on the latest iteration, so nothing can have moved.
        if (latestIteration is { } n && context?.IterationContext?.FirstComparingIteration == n)
        {
            return "current";
        }

        // Azure DevOps widened the anchor to whole lines, which it does when the code survives.
        if (trackedEnd?.Offset == EndOfLineOffset)
        {
            return "tracked";
        }

        // A zero-width caret marks the join point where the code was.
        if (trackedStart is { Offset: 1 } start && trackedEnd is { Offset: 1 } end && start.Line == end.Line)
        {
            return "deleted";
        }

        return "unverified";
    }

    private static int? ToColumn(int? offset)
    {
        return offset is > 0 and not EndOfLineOffset ? offset : null;
    }

    private static IReadOnlyList<string> ToDisplayNames(IReadOnlyList<PullRequestThreadAuthorResponse>? identities)
    {
        if (identities is null || identities.Count == 0)
        {
            return Array.Empty<string>();
        }

        var names = new List<string>(identities.Count);
        foreach (var identity in identities)
        {
            if (!string.IsNullOrEmpty(identity.DisplayName))
            {
                names.Add(identity.DisplayName);
            }
        }

        return names;
    }

    private PullRequest MapToPullRequest(PullRequestItemResponse dto)
    {
        var repoName = dto.Repository?.Name
            ?? throw new DefectException($"Pull request {dto.PullRequestId.ToString(CultureInfo.InvariantCulture)} has no repository.");
        var webUrl = server.UrlOf(ServerScope.Project, $"_git/{repoName}/pullrequest/{dto.PullRequestId.ToString(CultureInfo.InvariantCulture)}");

        var dtoReviewers = dto.Reviewers ?? [];
        var reviewers = new List<PullRequestReviewer>(dtoReviewers.Count);
        foreach (var r in dtoReviewers)
        {
            reviewers.Add(ToReviewer(r));
        }

        var dtoLabels = dto.Labels ?? [];
        var labels = new List<string>(dtoLabels.Count);
        foreach (var label in dtoLabels)
        {
            if (label.Active)
            {
                labels.Add(label.Name);
            }
        }

        return new PullRequest
        {
            Id = dto.PullRequestId,
            CodeReviewId = dto.CodeReviewId,
            ProjectId = string.IsNullOrEmpty(dto.Repository.Project?.Id) ? null : dto.Repository.Project.Id,
            Title = dto.Title,
            AuthorDisplayName = dto.CreatedBy?.DisplayName ?? string.Empty,
            Status = dto.Status,
            IsDraft = dto.IsDraft,
            RepoName = repoName,
            SourceBranch = StripRefsHeads(dto.SourceRefName),
            TargetBranch = StripRefsHeads(dto.TargetRefName),
            CreatedDate = dto.CreationDate,
            ClosedDate = dto.ClosedDate,
            Reviewers = reviewers,
            MergeStatus = dto.MergeStatus,
            LastMergeSourceCommit = ToCommitId(dto.LastMergeSourceCommit),
            LastMergeTargetCommit = ToCommitId(dto.LastMergeTargetCommit),
            Labels = labels,
            WebUrl = webUrl,
            Description = dto.Description ?? string.Empty,
        };
    }

    private static string? ToCommitId(PullRequestCommitRefResponse? commitRef)
    {
        return string.IsNullOrEmpty(commitRef?.CommitId) ? null : commitRef.CommitId;
    }

    private static string StripRefsHeads(string refName)
    {
        return refName.StartsWith(RefsHeadsPrefix, StringComparison.Ordinal)
            ? refName.Substring(RefsHeadsPrefix.Length)
            : refName;
    }

    private sealed class ThreadPosition
    {
        public string? FilePath { get; init; }

        public string? Side { get; init; }

        public int? StartLine { get; init; }

        public int? EndLine { get; init; }

        public string? State { get; init; }

        public string? OrigFilePath { get; init; }

        public int? OrigStartLine { get; init; }

        public int? OrigEndLine { get; init; }

        public int? OrigStartColumn { get; init; }

        public int? OrigEndColumn { get; init; }
    }
}
