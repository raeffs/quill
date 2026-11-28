using System.Text.Json.Serialization;

namespace Quill.AzureDevOps.Dto;

internal sealed class SetVoteBody
{
    [JsonPropertyName("vote")]
    public required int Vote { get; init; }

    [JsonPropertyName("isReapprove")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? IsReapprove { get; init; }

    [JsonPropertyName("isRequired")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? IsRequired { get; init; }
}
