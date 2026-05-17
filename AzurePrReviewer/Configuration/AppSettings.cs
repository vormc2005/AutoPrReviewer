namespace AzurePrReviewer.Configuration;

public class AzureDevOpsOptions
{
    public const string Section = "AzureDevOps";

    public string OrganizationUrl { get; set; } = string.Empty;
    public string PersonalAccessToken { get; set; } = string.Empty;
    public string WebhookUsername { get; set; } = "reviewer";
    public string WebhookPassword { get; set; } = string.Empty;
    public int MaxDiffLines { get; set; } = 800;
}

public class OllamaOptions
{
    public const string Section = "Ollama";

    public string BaseUrl { get; set; } = "http://ollama:11434";
    public string Model { get; set; } = "qwen2.5-coder:7b";
}
