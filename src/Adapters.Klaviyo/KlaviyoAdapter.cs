using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Core;
using Core.Ports;
using Microsoft.Extensions.Logging;

namespace Adapters.Klaviyo;

/// <summary>
/// MARKETING ADAPTER for Klaviyo. Implements the marketing port: create/update
/// the profile, then add it to the Buyers or Sellers list. The orchestrator
/// neither knows nor cares that this is Klaviyo — swap in a Braze adapter and
/// the pipeline is unchanged.
/// </summary>
public sealed class KlaviyoAdapter : IMarketingPlatformAdapter
{
    private readonly HttpClient _http;
    private readonly KlaviyoOptions _options;
    private readonly ILogger<KlaviyoAdapter> _logger;

    public string SystemName => "klaviyo";

    public KlaviyoAdapter(HttpClient http, KlaviyoOptions options, ILogger<KlaviyoAdapter> logger)
    {
        _http = http;
        _options = options;
        _logger = logger;

        _http.BaseAddress ??= new Uri("https://a.klaviyo.com/");
        _http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Klaviyo-API-Key", _options.ApiKey);
        _http.DefaultRequestHeaders.Remove("revision");
        _http.DefaultRequestHeaders.Add("revision", _options.ApiRevision);
    }

    public async Task UpsertAndAssignAudienceAsync(
        CustomerProfile profile,
        CancellationToken cancellationToken = default)
    {
        var profileId = await UpsertProfileAsync(profile, cancellationToken);
        var listId = ResolveListId(profile.ProfileType);
        await AddToListAsync(listId, profileId, cancellationToken);

        _logger.LogInformation(
            "Klaviyo: {Email} upserted ({ProfileId}) and added to list {ListId}.",
            profile.Email, profileId, listId);
    }

    private async Task<string> UpsertProfileAsync(
        CustomerProfile profile,
        CancellationToken cancellationToken)
    {
        var payload = new
        {
            data = new
            {
                type = "profile",
                attributes = new
                {
                    email = profile.Email,
                    first_name = profile.FirstName,
                    last_name = profile.LastName,
                    properties = new Dictionary<string, string>
                    {
                        ["profile_type"] = profile.ProfileType.ToString().ToLowerInvariant(),
                        ["source"] = profile.SourceSystem
                    }
                }
            }
        };
        var body = JsonSerializer.Serialize(payload);

        using var content = new StringContent(body, Encoding.UTF8, "application/json");
        using var resp = await _http.PostAsync("api/profile-import", content, cancellationToken);

        var json = await resp.Content.ReadAsStringAsync(cancellationToken);
        if (!resp.IsSuccessStatusCode)
        {
            _logger.LogError("Klaviyo profile upsert failed ({Status}): {Body}",
                resp.StatusCode, json);
            resp.EnsureSuccessStatusCode();
        }

        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("data").GetProperty("id").GetString()!;
    }

    private async Task AddToListAsync(
        string listId,
        string profileId,
        CancellationToken cancellationToken)
    {
        var body = $$"""
        { "data": [ { "type": "profile", "id": "{{profileId}}" } ] }
        """;

        using var content = new StringContent(body, Encoding.UTF8, "application/json");
        using var resp = await _http.PostAsync(
            $"api/lists/{listId}/relationships/profiles",
            content, cancellationToken);

        if (!resp.IsSuccessStatusCode)
        {
            var json = await resp.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogError("Klaviyo list add failed ({Status}): {Body}", resp.StatusCode, json);
            resp.EnsureSuccessStatusCode();
        }
    }

    private string ResolveListId(ProfileType type) => type switch
    {
        ProfileType.Buyer => _options.BuyersListId,
        ProfileType.Seller => _options.SellersListId,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown profile type.")
    };
}