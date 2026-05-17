using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using AzurePrReviewer.Configuration;
using AzurePrReviewer.Models;
using Microsoft.Extensions.Options;

namespace AzurePrReviewer.Services;

public interface ICodeReviewService
{
    Task<string> ReviewAsync(string prTitle, string? prDescription, List<FileDiff> diffs, CancellationToken ct = default);
}

public class CodeReviewService(
    HttpClient http,
    IOptions<OllamaOptions> options,
    IOptions<AzureDevOpsOptions> adoOptions,
    ILogger<CodeReviewService> logger)
    : ICodeReviewService
{
    private readonly OllamaOptions _opts = options.Value;
    private readonly int _maxDiffLines = adoOptions.Value.MaxDiffLines;
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    public async Task<string> ReviewAsync(string prTitle, string? prDescription, List<FileDiff> diffs, CancellationToken ct = default)
    {
        var diffText = BuildDiffText(diffs);
        if (string.IsNullOrWhiteSpace(diffText))
            return "No reviewable file changes found in this pull request.";

        var systemPrompt = """
            You are an expert code reviewer. Analyze the provided pull request diff and give concise, actionable feedback.

            Focus on:
            - Bugs, logic errors, and edge cases
            - Security vulnerabilities (injection, secrets in code, improper validation)
            - Performance issues (N+1 queries, unnecessary allocations, blocking calls)
            - Code quality (naming, readability, unnecessary complexity)
            - Missing error handling at system boundaries

            Format your response in markdown with these sections (omit any section if there's nothing to report):
            ## Summary
            One-paragraph overview of the changes.

            ## Issues
            Numbered list of problems found (prefix severity: 🔴 Critical, 🟡 Warning, 🔵 Suggestion).

            ## Positives
            What was done well (keep brief).

            Keep the total response under 600 words. Be direct — skip praise for obviously correct code.
            """;

        var userMessage = $"""
            ## Pull Request: {prTitle}
            {(string.IsNullOrWhiteSpace(prDescription) ? "" : $"\n**Description:** {prDescription}\n")}
            ## Changes
            {diffText}
            """;

        var request = new OllamaChatRequest
        {
            Model = _opts.Model,
            Messages =
            [
                new OllamaMessage { Role = "system", Content = systemPrompt },
                new OllamaMessage { Role = "user", Content = userMessage }
            ],
            Stream = false
        };

        logger.LogInformation("Sending {FileCount} file(s) to Ollama ({Model}) for review", diffs.Count, _opts.Model);

        var url = $"{_opts.BaseUrl.TrimEnd('/')}/api/chat";
        var body = JsonSerializer.Serialize(request, _json);
        var httpRequest = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };

        var httpResponse = await http.SendAsync(httpRequest, ct);
        httpResponse.EnsureSuccessStatusCode();

        var result = await httpResponse.Content.ReadFromJsonAsync<OllamaChatResponse>(_json, ct);
        return result?.Message?.Content ?? "Review could not be generated.";
    }

    private string BuildDiffText(List<FileDiff> diffs)
    {
        var sb = new StringBuilder();
        var totalLines = 0;

        foreach (var diff in diffs.OrderBy(d => d.FilePath))
        {
            if (totalLines >= _maxDiffLines) break;

            sb.AppendLine($"### {diff.ChangeType.ToUpperInvariant()}: {diff.FilePath}");

            if (diff.ChangeType == "add" && diff.ModifiedContent is not null)
                AppendFileLines(sb, diff.ModifiedContent, "+", ref totalLines);
            else if (diff.ChangeType == "delete" && diff.OriginalContent is not null)
                AppendFileLines(sb, diff.OriginalContent, "-", ref totalLines);
            else
            {
                if (diff.OriginalContent is not null)
                    AppendFileLines(sb, diff.OriginalContent, "-", ref totalLines);
                if (diff.ModifiedContent is not null)
                    AppendFileLines(sb, diff.ModifiedContent, "+", ref totalLines);
            }

            sb.AppendLine();
        }

        return sb.ToString();
    }

    private static void AppendFileLines(StringBuilder sb, string content, string prefix, ref int totalLines)
    {
        sb.AppendLine("```");
        foreach (var line in content.Split('\n').Take(200))
        {
            sb.AppendLine($"{prefix} {line}");
            totalLines++;
        }
        sb.AppendLine("```");
    }
}

file class OllamaChatRequest
{
    [JsonPropertyName("model")]
    public string Model { get; set; } = string.Empty;

    [JsonPropertyName("messages")]
    public List<OllamaMessage> Messages { get; set; } = [];

    [JsonPropertyName("stream")]
    public bool Stream { get; set; } = false;
}

file class OllamaMessage
{
    [JsonPropertyName("role")]
    public string Role { get; set; } = string.Empty;

    [JsonPropertyName("content")]
    public string Content { get; set; } = string.Empty;
}

file class OllamaChatResponse
{
    [JsonPropertyName("message")]
    public OllamaMessage? Message { get; set; }
}
