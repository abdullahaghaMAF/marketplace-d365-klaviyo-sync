namespace Adapters.Klaviyo;

/// <summary>Config for the Klaviyo adapter — bound from app settings, never hard-coded.</summary>
public sealed class KlaviyoOptions
{
    public string ApiKey { get; set; } = "";          // pk_... private key
    public string BuyersListId { get; set; } = "";    // e.g. UYgi7T
    public string SellersListId { get; set; } = "";   // e.g. W4zSwr
    public string ApiRevision { get; set; } = "2024-10-15";
}