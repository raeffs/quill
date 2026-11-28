using System.Text.Json.Serialization;

namespace Quill.AzureDevOps.Dto;

internal sealed class UpdateThreadStatusBody
{
    [JsonPropertyName("status")]
    public required string Status { get; init; }
}
