using System.Text.Json.Serialization;

namespace AzurePrReviewer.Models;

public class AdoWebhookPayload
{
    [JsonPropertyName("eventType")]
    public string EventType { get; set; } = string.Empty;

    [JsonPropertyName("resource")]
    public PullRequestResource Resource { get; set; } = new();
}

public class PullRequestResource
{
    [JsonPropertyName("pullRequestId")]
    public int PullRequestId { get; set; }

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("sourceRefName")]
    public string SourceRefName { get; set; } = string.Empty;

    [JsonPropertyName("targetRefName")]
    public string TargetRefName { get; set; } = string.Empty;

    [JsonPropertyName("repository")]
    public AdoRepository Repository { get; set; } = new();

    [JsonPropertyName("lastMergeSourceCommit")]
    public AdoCommit? LastMergeSourceCommit { get; set; }

    [JsonPropertyName("lastMergeTargetCommit")]
    public AdoCommit? LastMergeTargetCommit { get; set; }
}

public class AdoRepository
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("project")]
    public AdoProject Project { get; set; } = new();
}

public class AdoProject
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;
}

public class AdoCommit
{
    [JsonPropertyName("commitId")]
    public string CommitId { get; set; } = string.Empty;
}
