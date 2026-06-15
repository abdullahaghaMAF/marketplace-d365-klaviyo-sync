namespace Core.Ports;

/// <summary>
/// MARKETING PORT. Any marketing/ESP platform that should receive customers
/// implements this. Klaviyo is the first implementation; Braze, Mailchimp,
/// or HubSpot would be swap-ins with zero change to the core.
/// </summary>
public interface IMarketingPlatformAdapter
{
    string SystemName { get; }

    /// <summary>
    /// Push (create or update) the profile into the marketing platform AND
    /// place it in the audience matching its ProfileType. Idempotent:
    /// re-running must not create duplicates.
    /// </summary>
    Task UpsertAndAssignAudienceAsync(
        CustomerProfile profile,
        CancellationToken cancellationToken = default);
}