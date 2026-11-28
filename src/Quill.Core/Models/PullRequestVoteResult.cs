using System.Text.Json.Serialization;

namespace Quill.Core.Models;

public class PullRequestVoteResult
{
    [JsonPropertyName("id")]
    public required int Id { get; init; }

    [JsonPropertyName("myVote")]
    public required string MyVote { get; init; }

    [JsonPropertyName("myIsRequired")]
    public required bool MyIsRequired { get; init; }
}
