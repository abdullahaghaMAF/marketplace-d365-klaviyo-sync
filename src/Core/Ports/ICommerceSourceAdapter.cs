namespace Core.Ports;

/// <summary>
/// SOURCE PORT. Any commerce platform that wants to feed customers into the
/// pipeline implements this. Magento is the first implementation; Shopify,
/// BigCommerce, or a JSON mock are drop-in replacements — the orchestrator
/// only ever sees this interface, never a concrete system.
/// </summary>
public interface ICommerceSourceAdapter
{
    /// <summary>Identifies the system, e.g. "magento". Used to stamp SourceSystem.</summary>
    string SystemName { get; }

    /// <summary>
    /// Return profiles changed since the given watermark. Implementations
    /// translate their native customer schema into the canonical model.
    /// </summary>
    Task<IReadOnlyList<CustomerProfile>> GetChangedProfilesAsync(
        DateTimeOffset since,
        CancellationToken cancellationToken = default);
}