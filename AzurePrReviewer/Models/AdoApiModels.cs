using System.Text.Json.Serialization;

namespace AzurePrReviewer.Models;

public class PrIterationsResponse
{
    [JsonPropertyName("value")]
    public List<PrIteration> Value { get; set; } = [];
}

public class PrIteration
{
    [JsonPropertyName("id")]
    public int Id { get; set; }
}

public class PrChangesResponse
{
    [JsonPropertyName("changeEntries")]
    public List<ChangeEntry> ChangeEntries { get; set; } = [];
}

public class ChangeEntry
{
    [JsonPropertyName("changeType")]
    public string ChangeType { get; set; } = string.Empty;

    [JsonPropertyName("item")]
    public ChangeItem Item { get; set; } = new();
}

public class ChangeItem
{
    [JsonPropertyName("path")]
    public string Path { get; set; } = string.Empty;

    [JsonPropertyName("isFolder")]
    public bool IsFolder { get; set; }
}

public class FileDiff
{
    public string FilePath { get; set; } = string.Empty;
    public string ChangeType { get; set; } = string.Empty;
    public string? OriginalContent { get; set; }
    public string? ModifiedContent { get; set; }
}

public class PrCommentThread
{
    [JsonPropertyName("comments")]
    public List<PrComment> Comments { get; set; } = [];

    [JsonPropertyName("status")]
    public string Status { get; set; } = "active";
}

public class PrComment
{
    [JsonPropertyName("parentCommentId")]
    public int ParentCommentId { get; set; } = 0;

    [JsonPropertyName("content")]
    public string Content { get; set; } = string.Empty;

    [JsonPropertyName("commentType")]
    public int CommentType { get; set; } = 1;
}
