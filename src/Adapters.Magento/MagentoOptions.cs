namespace Adapters.Magento;

/// <summary>Config for the Magento source adapter — bound from app settings.</summary>
public sealed class MagentoOptions
{
    /// <summary>Base URL of the Magento store, e.g. https://magento.test</summary>
    public string BaseUrl { get; set; } = "";

    /// <summary>Admin or integration Bearer token for the REST API.</summary>
    public string AccessToken { get; set; } = "";

    /// <summary>
    /// Customer group id treated as "Buyer" (Magento default General = 1).
    /// Any other group id maps to Seller. Native customer-group segmentation.
    /// </summary>
    public int BuyerGroupId { get; set; } = 1;
}