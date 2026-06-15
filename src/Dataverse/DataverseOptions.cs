namespace Dataverse;

/// <summary>Config for connecting to D365 CE / Dataverse via app registration.</summary>
public sealed class DataverseOptions
{
    public string Url { get; set; } = "";        // https://yourorg.crm.dynamics.com
    public string TenantId { get; set; } = "";
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";

    // Option-set integer values for the Profile Type choice column.
    // Grab these from the maker portal (the numbers next to Buyer/Seller).
    public int BuyerChoiceValue { get; set; }
    public int SellerChoiceValue { get; set; }
}