using Core;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using System.Net;

namespace Functions;

/// <summary>
/// Two ways to fire the same orchestrator:
///  - TimerSync runs on a schedule (the "real" delta sync).
///  - ManualSync is an HTTP trigger so you can run it on demand in the demo.
/// Both call the identical SyncOrchestrator — no logic duplicated.
/// </summary>
public sealed class SyncFunctions
{
    private readonly SyncOrchestrator _orchestrator;
    private readonly ILogger<SyncFunctions> _logger;

    public SyncFunctions(SyncOrchestrator orchestrator, ILogger<SyncFunctions> logger)
    {
        _orchestrator = orchestrator;
        _logger = logger;
    }

    [Function("TimerSync")]
    public async Task TimerSync(
        [TimerTrigger("0 */5 * * * *")] TimerInfo timer,
        CancellationToken cancellationToken)
    {
        var since = DateTimeOffset.UtcNow.AddHours(-24);
        var count = await _orchestrator.RunAsync(since, cancellationToken);
        _logger.LogInformation("TimerSync processed {Count} profile(s).", count);
    }

    [Function("ManualSync")]
    public async Task<HttpResponseData> ManualSync(
        [HttpTrigger(AuthorizationLevel.Function, "get", "post")] HttpRequestData req,
        CancellationToken cancellationToken)
    {
        var since = DateTimeOffset.MinValue;
        var count = await _orchestrator.RunAsync(since, cancellationToken);

        var resp = req.CreateResponse(HttpStatusCode.OK);
        await resp.WriteStringAsync($"Sync complete. Processed {count} profile(s).", cancellationToken);
        return resp;
    }
}