using Adapters.Klaviyo;
using Adapters.Mock;
using Core;
using Core.Ports;
using Dataverse;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;

var builder = FunctionsApplication.CreateBuilder(args);
builder.ConfigureFunctionsWebApplication();

var config = builder.Configuration;
config.AddJsonFile("local.settings.json", optional: true, reloadOnChange: false);
var services = builder.Services;

// ---- Config binding ----

var dataverseOptions = new DataverseOptions
{
    Url          = config["Dataverse:Url"]          ?? "",
    TenantId     = config["Dataverse:TenantId"]     ?? "",
    ClientId     = config["Dataverse:ClientId"]     ?? "",
    ClientSecret = config["Dataverse:ClientSecret"] ?? "",
    BuyerChoiceValue  = int.Parse(config["Dataverse:BuyerChoiceValue"]  ?? "0"),
    SellerChoiceValue = int.Parse(config["Dataverse:SellerChoiceValue"] ?? "0"),
};
services.AddSingleton(dataverseOptions);

var klaviyoOptions = new KlaviyoOptions
{
    ApiKey        = config["Klaviyo:ApiKey"]        ?? "",
    BuyersListId  = config["Klaviyo:BuyersListId"]  ?? "",
    SellersListId = config["Klaviyo:SellersListId"] ?? "",
};
services.AddSingleton(klaviyoOptions);

// ---- Hub + marketing ----

services.AddSingleton<ICustomerHub, DataverseCustomerHub>();
services.AddHttpClient<IMarketingPlatformAdapter, KlaviyoAdapter>();

// ---- SOURCE ADAPTER SELECTION: the pluggability switch ----
// Change SourceAdapter from "mock" to "magento" → whole pipeline swaps, zero code change.

var sourceAdapter = (config["SourceAdapter"] ?? "mock").ToLowerInvariant();

switch (sourceAdapter)
{
    case "mock":
        var mockPath = config["Mock:FilePath"] ?? "mock-customers.json";
        services.AddSingleton<ICommerceSourceAdapter>(sp =>
            new MockCommerceAdapter(
                mockPath,
                sp.GetRequiredService<ILogger<MockCommerceAdapter>>()));
        break;

    case "magento":
        services.AddSingleton(sp =>
        {
            var opts = new Adapters.Magento.MagentoOptions();
            config.GetSection("Magento").Bind(opts);
            return opts;
        });
        services.AddHttpClient<Core.Ports.ICommerceSourceAdapter, Adapters.Magento.MagentoAdapter>()
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
            {
                // Local Magento uses a self-signed cert — accept it for the POC only.
                ServerCertificateCustomValidationCallback =
                    HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
            });
        break;

    default:
        throw new InvalidOperationException($"Unknown SourceAdapter '{sourceAdapter}'.");
}

services.AddSingleton<SyncOrchestrator>();

builder.Build().Run();