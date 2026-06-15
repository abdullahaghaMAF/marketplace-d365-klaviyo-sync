using Core.Ports;
using Microsoft.Extensions.Logging;

namespace Core;

/// <summary>
/// The heart of the pipeline. Depends ONLY on the three ports — it has no idea
/// whether the source is Magento or a mock, or whether marketing is Klaviyo or
/// Braze. Swapping any adapter never touches this class.
/// </summary>
public sealed class SyncOrchestrator
{
    private readonly ICommerceSourceAdapter _source;
    private readonly ICustomerHub _hub;
    private readonly IMarketingPlatformAdapter _marketing;
    private readonly ILogger<SyncOrchestrator> _logger;

    public SyncOrchestrator(
        ICommerceSourceAdapter source,
        ICustomerHub hub,
        IMarketingPlatformAdapter marketing,
        ILogger<SyncOrchestrator> logger)
    {
        _source = source;
        _hub = hub;
        _marketing = marketing;
        _logger = logger;
    }

    /// <summary>
    /// Run one sync pass: pull changed profiles from the source since the
    /// watermark, upsert each into the hub, then push each to marketing.
    /// Returns the number of profiles processed.
    /// </summary>
    public async Task<int> RunAsync(
        DateTimeOffset since,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "Sync started. Source={Source} Since={Since:o}",
            _source.SystemName, since);

        var profiles = await _source.GetChangedProfilesAsync(since, cancellationToken);
        _logger.LogInformation("Fetched {Count} changed profile(s).", profiles.Count);

        var processed = 0;
        var failed = 0;

        foreach (var profile in profiles)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                // Hub first: D365 is the system of record. If marketing fails,
                // we still have a correct customer record and can re-run safely.
                var contactId = await _hub.UpsertContactAsync(profile, cancellationToken);

                // Then fan out to marketing.
                await _marketing.UpsertAndAssignAudienceAsync(profile, cancellationToken);

                processed++;
                _logger.LogInformation(
                    "Synced {Email} ({Type}) → contact {ContactId}.",
                    profile.Email, profile.ProfileType, contactId);
            }
            catch (Exception ex)
            {
                // Per-profile isolation: one bad record must not abort the batch.
                failed++;
                _logger.LogError(ex,
                    "Failed to sync {Email}. Continuing with the rest.",
                    profile.Email);
            }
        }

        _logger.LogInformation(
            "Sync finished. Processed={Processed} Failed={Failed}.",
            processed, failed);

        return processed;
    }
}