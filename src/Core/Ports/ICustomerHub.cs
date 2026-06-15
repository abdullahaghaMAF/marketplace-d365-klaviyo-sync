namespace Core.Ports;

/// <summary>
/// HUB PORT. The system of record for Customer 360 (D365 CE / Dataverse).
/// Behind an interface so the orchestrator depends on "a hub", not on
/// Dataverse specifically — keeps Core free of any CRM SDK reference.
/// </summary>
public interface ICustomerHub
{
    /// <summary>
    /// Upsert the canonical profile into the hub using the source's external
    /// ID as the idempotency key (Dataverse alternate key). Returns the hub's
    /// own record id for the contact.
    /// </summary>
    Task<string> UpsertContactAsync(
        CustomerProfile profile,
        CancellationToken cancellationToken = default);
}