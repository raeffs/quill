using System.Text.Json.Serialization;

namespace Quill.AzureDevOps.Dto;

internal sealed class CreateThreadCommentBody
{
    [JsonPropertyName("content")]
    public required string Content { get; init; }

    [JsonPropertyName("parentCommentId")]
    public required int ParentCommentId { get; init; }

    [JsonPropertyName("commentType")]
    public required int CommentType { get; init; }
}
