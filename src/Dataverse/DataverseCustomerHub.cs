using Core;
using Core.Ports;
using Microsoft.PowerPlatform.Dataverse.Client;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Extensions.Logging;

namespace Dataverse;

/// <summary>
/// HUB ADAPTER. Implements ICustomerHub against D365 CE / Dataverse.
/// Upserts a Contact keyed on the Magento Customer ID alternate key, so
/// re-running never duplicates. This is the Customer 360 system of record.
/// </summary>
public sealed class DataverseCustomerHub : ICustomerHub
{
    private readonly ServiceClient _client;
    private readonly DataverseOptions _options;
    private readonly ILogger<DataverseCustomerHub> _logger;

    // Logical names of your custom columns (publisher prefix creb0_).
    private const string ProfileTypeField = "creb0_profiletype";
    private const string MagentoIdField   = "creb0_magentocustomerid";
    private const string SourceField      = "creb0_source";
    private const string AlternateKey     = "creb0_magentocustomerid";

    public DataverseCustomerHub(
        DataverseOptions options,
        ILogger<DataverseCustomerHub> logger)
    {
        _options = options;
        _logger = logger;

        var connectionString =
            $"AuthType=ClientSecret;Url={options.Url};" +
            $"ClientId={options.ClientId};ClientSecret={options.ClientSecret};";
        _client = new ServiceClient(connectionString);

        if (!_client.IsReady)
            throw new InvalidOperationException(
                $"Dataverse connection failed: {_client.LastError}");
    }

    public async Task<string> UpsertContactAsync(
        CustomerProfile profile,
        CancellationToken cancellationToken = default)
    {
        var magentoId = profile.ExternalIds.TryGetValue(profile.SourceSystem, out var id)
            ? id
            : profile.ExternalIds.Values.FirstOrDefault()
              ?? throw new InvalidOperationException("Profile has no external id for the alt key.");

        var contact = new Entity("contact", AlternateKey, magentoId)
        {
            ["emailaddress1"] = profile.Email,
            ["firstname"]     = profile.FirstName,
            ["lastname"]      = profile.LastName ?? "(unknown)",
            [MagentoIdField]  = magentoId,
            [SourceField]     = profile.SourceSystem,
            [ProfileTypeField] = new OptionSetValue(
                profile.ProfileType == ProfileType.Buyer
                    ? _options.BuyerChoiceValue
                    : _options.SellerChoiceValue)
        };

        var request = new UpsertRequest { Target = contact };
        var response = (UpsertResponse)await Task.Run(
            () => _client.Execute(request), cancellationToken);

        var recordId = response.Target.Id.ToString();
        _logger.LogInformation(
            "Dataverse upsert: {Email} → contact {Id} (created={Created}).",
            profile.Email, recordId, response.RecordCreated);

        return recordId;
    }
}