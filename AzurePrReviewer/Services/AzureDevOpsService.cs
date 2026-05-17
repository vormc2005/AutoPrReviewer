using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using AzurePrReviewer.Configuration;
using AzurePrReviewer.Models;
using Microsoft.Extensions.Options;

namespace AzurePrReviewer.Services;

public interface IAzureDevOpsService
{
    Task<List<FileDiff>> GetPrDiffAsync(string project, string repoId, int pullRequestId,
        string? sourceCommit, string? targetCommit, CancellationToken ct = default);
    Task PostReviewCommentAsync(string project, string repoId, int pullRequestId, string comment,
        CancellationToken ct = default);
}

public class AzureDevOpsService(HttpClient http, IOptions<AzureDevOpsOptions> options, ILogger<AzureDevOpsService> logger)
    : IAzureDevOpsService
{
    private readonly AzureDevOpsOptions _opts = options.Value;
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    public async Task<List<FileDiff>> GetPrDiffAsync(string project, string repoId, int pullRequestId,
        string? sourceCommit, string? targetCommit, CancellationToken ct = default)
    {
        // Get the latest PR iteration
        var iterationId = await GetLatestIterationIdAsync(project, repoId, pullRequestId, ct);
        var changes = await GetIterationChangesAsync(project, repoId, pullRequestId, iterationId, ct);

        var diffs = new List<FileDiff>();
        var filesToFetch = changes
            .Where(c => !c.Item.IsFolder && IsReviewableFile(c.Item.Path))
            .Take(50) // cap at 50 files to avoid huge payloads
            .ToList();

        await Parallel.ForEachAsync(filesToFetch, new ParallelOptions { MaxDegreeOfParallelism = 5, CancellationToken = ct },
            async (change, innerCt) =>
            {
                var diff = new FileDiff
                {
                    FilePath = change.Item.Path,
                    ChangeType = change.ChangeType
                };

                if (change.ChangeType != "delete" && sourceCommit is not null)
                    diff.ModifiedContent = await GetFileContentAsync(project, repoId, change.Item.Path, sourceCommit, innerCt);

                if (change.ChangeType is "edit" or "rename" or "delete" && targetCommit is not null)
                    diff.OriginalContent = await GetFileContentAsync(project, repoId, change.Item.Path, targetCommit, innerCt);

                lock (diffs) diffs.Add(diff);
            });

        return diffs;
    }

    public async Task PostReviewCommentAsync(string project, string repoId, int pullRequestId, string comment,
        CancellationToken ct = default)
    {
        var thread = new PrCommentThread
        {
            Comments = [new PrComment { Content = comment }],
            Status = "active"
        };

        var url = $"{_opts.OrganizationUrl}/{project}/_apis/git/repositories/{repoId}/pullRequests/{pullRequestId}/threads?api-version=7.1";
        var body = JsonSerializer.Serialize(thread, _json);
        var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        AddAuth(request);

        var response = await http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(ct);
            logger.LogError("Failed to post PR comment: {Status} {Error}", response.StatusCode, error);
        }
    }

    private async Task<int> GetLatestIterationIdAsync(string project, string repoId, int prId, CancellationToken ct)
    {
        var url = $"{_opts.OrganizationUrl}/{project}/_apis/git/repositories/{repoId}/pullRequests/{prId}/iterations?api-version=7.1";
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        AddAuth(request);

        var response = await http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<PrIterationsResponse>(_json, ct);
        return result?.Value.LastOrDefault()?.Id ?? 1;
    }

    private async Task<List<ChangeEntry>> GetIterationChangesAsync(string project, string repoId, int prId, int iterationId, CancellationToken ct)
    {
        var url = $"{_opts.OrganizationUrl}/{project}/_apis/git/repositories/{repoId}/pullRequests/{prId}/iterations/{iterationId}/changes?api-version=7.1";
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        AddAuth(request);

        var response = await http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<PrChangesResponse>(_json, ct);
        return result?.ChangeEntries ?? [];
    }

    private async Task<string?> GetFileContentAsync(string project, string repoId, string path, string commitId, CancellationToken ct)
    {
        try
        {
            var url = $"{_opts.OrganizationUrl}/{project}/_apis/git/repositories/{repoId}/items?path={Uri.EscapeDataString(path)}&version={commitId}&versionType=commit&api-version=7.1";
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            AddAuth(request);

            var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) return null;

            return await response.Content.ReadAsStringAsync(ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not fetch content for {Path} at {Commit}", path, commitId);
            return null;
        }
    }

    private void AddAuth(HttpRequestMessage request)
    {
        var token = Convert.ToBase64String(Encoding.ASCII.GetBytes($":{_opts.PersonalAccessToken}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", token);
    }

    private static bool IsReviewableFile(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        return ext is ".cs" or ".ts" or ".tsx" or ".js" or ".jsx" or ".py" or ".go"
            or ".java" or ".kt" or ".rb" or ".rs" or ".cpp" or ".c" or ".h"
            or ".sql" or ".yaml" or ".yml" or ".json" or ".xml" or ".md";
    }
}
