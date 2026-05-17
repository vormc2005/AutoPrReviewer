using AzurePrReviewer.Configuration;
using AzurePrReviewer.Middleware;
using AzurePrReviewer.Models;
using AzurePrReviewer.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<AzureDevOpsOptions>(builder.Configuration.GetSection(AzureDevOpsOptions.Section));
builder.Services.Configure<OllamaOptions>(builder.Configuration.GetSection(OllamaOptions.Section));

builder.Services.AddHttpClient<IAzureDevOpsService, AzureDevOpsService>()
    .SetHandlerLifetime(TimeSpan.FromMinutes(5));

builder.Services.AddHttpClient<ICodeReviewService, CodeReviewService>()
    .SetHandlerLifetime(TimeSpan.FromMinutes(10)); // model inference can be slow

var app = builder.Build();

app.UseMiddleware<WebhookAuthMiddleware>();

app.MapGet("/health", () => Results.Ok(new { status = "healthy", timestamp = DateTime.UtcNow }));

app.MapPost("/webhook", (
    AdoWebhookPayload payload,
    IAzureDevOpsService adoService,
    ICodeReviewService reviewService,
    ILogger<Program> logger,
    CancellationToken ct) =>
{
    if (payload.EventType is not ("git.pullrequest.created" or "git.pullrequest.updated"))
    {
        logger.LogInformation("Ignoring event type: {EventType}", payload.EventType);
        return Results.Ok();
    }

    var pr = payload.Resource;
    logger.LogInformation("Reviewing PR #{PrId}: {Title}", pr.PullRequestId, pr.Title);

    _ = Task.Run(async () =>
    {
        try
        {
            var diffs = await adoService.GetPrDiffAsync(
                pr.Repository.Project.Name,
                pr.Repository.Id,
                pr.PullRequestId,
                pr.LastMergeSourceCommit?.CommitId,
                pr.LastMergeTargetCommit?.CommitId);

            var review = await reviewService.ReviewAsync(pr.Title, pr.Description, diffs);

            var header = $"## AI Code Review — PR #{pr.PullRequestId}\n\n";
            await adoService.PostReviewCommentAsync(
                pr.Repository.Project.Name,
                pr.Repository.Id,
                pr.PullRequestId,
                header + review);

            logger.LogInformation("Review posted for PR #{PrId}", pr.PullRequestId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to review PR #{PrId}", pr.PullRequestId);
        }
    }, CancellationToken.None);

    return Results.Accepted();
});

app.Run();
