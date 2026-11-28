using System.Text.Json.Serialization;
using Quill.AzureDevOps.Dto;

namespace Quill.AzureDevOps;

[JsonSerializable(typeof(List<JsonPatchOperation>))]
[JsonSerializable(typeof(WorkItemResponse))]
[JsonSerializable(typeof(CreatedWorkItemResponse))]
[JsonSerializable(typeof(RelationValue))]
[JsonSerializable(typeof(WorkItemsBatchRequest))]
[JsonSerializable(typeof(WorkItemsBatchResponse))]
[JsonSerializable(typeof(WiqlQueryRequest))]
[JsonSerializable(typeof(WiqlQueryResponse))]
[JsonSerializable(typeof(CommentsResponse))]
[JsonSerializable(typeof(PullRequestListResponse))]
[JsonSerializable(typeof(PullRequestItemResponse))]
[JsonSerializable(typeof(PolicyEvaluationListResponse))]
[JsonSerializable(typeof(PullRequestThreadsResponse))]
[JsonSerializable(typeof(PullRequestWorkItemRefsResponse))]
[JsonSerializable(typeof(PullRequestIterationsResponse))]
[JsonSerializable(typeof(CreatePullRequestBody))]
[JsonSerializable(typeof(EditPullRequestBody))]
[JsonSerializable(typeof(CreateThreadCommentBody))]
[JsonSerializable(typeof(PullRequestThreadCommentResponse))]
[JsonSerializable(typeof(UpdateThreadStatusBody))]
[JsonSerializable(typeof(PullRequestThreadResponse))]
[JsonSerializable(typeof(GitRepositoryResponse))]
[JsonSerializable(typeof(RunPipelineBody))]
[JsonSerializable(typeof(UpdateBuildBody))]
[JsonSerializable(typeof(QueuedRunResponse))]
[JsonSerializable(typeof(BuildResponse))]
[JsonSerializable(typeof(BuildDefinitionListResponse))]
[JsonSerializable(typeof(BuildListResponse))]
[JsonSerializable(typeof(TimelineResponse))]
[JsonSerializable(typeof(BuildLogLinesResponse))]
[JsonSerializable(typeof(BuildLogListResponse))]
[JsonSerializable(typeof(TestRunListResponse))]
[JsonSerializable(typeof(TestResultListResponse))]
[JsonSerializable(typeof(ApiErrorResponse))]
[JsonSerializable(typeof(ConnectionDataResponse))]
[JsonSerializable(typeof(IdentitySearchResponse))]
internal sealed partial class AzureDevOpsJsonContext : JsonSerializerContext
{
}
