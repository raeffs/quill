using System.Text.Json.Serialization;

namespace Quill.Core.Models;

public class PullRequestThreadStatusResult
{
    [JsonPropertyName("id")]
    public required int Id { get; init; }

    [JsonPropertyName("status")]
    public required string Status { get; init; }

    [JsonPropertyName("lastUpdatedDate")]
    public required string LastUpdatedDate { get; init; }
}
