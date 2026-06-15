namespace Core;

/// <summary>
/// The canonical, system-agnostic representation of a marketplace customer.
/// No adapter writes to another adapter's model — everything translates
/// to and from THIS type. That is what makes the pattern pluggable.
/// </summary>
public sealed class CustomerProfile
{
    /// <summary>Email is the natural identity across all systems.</summary>
    public required string Email { get; init; }

    public string? FirstName { get; init; }
    public string? LastName { get; init; }

    /// <summary>Buyer or Seller — the marketplace distinction that drives routing.</summary>
    public required ProfileType ProfileType { get; init; }

    /// <summary>
    /// External IDs keyed by system name, e.g. { "magento": "42" }.
    /// A dictionary — NOT a hard-coded MagentoId — so a new source system
    /// adds itself without changing this model.
    /// </summary>
    public Dictionary<string, string> ExternalIds { get; init; } = new();

    /// <summary>Which system this profile originated from (e.g. "magento").</summary>
    public required string SourceSystem { get; init; }

    /// <summary>Last modified time in the source system; drives delta sync.</summary>
    public DateTimeOffset? SourceUpdatedAt { get; init; }
}

public enum ProfileType
{
    Buyer,
    Seller
}