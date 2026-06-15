using System.Net.Http.Headers;
using System.Text.Json;
using Core;
using Core.Ports;
using Microsoft.Extensions.Logging;

namespace Adapters.Magento;

/// <summary>
/// SOURCE ADAPTER for Magento Open Source. Implements the same
/// ICommerceSourceAdapter port as the mock — swapping mock→magento is a
/// one-line config change, zero changes to orchestrator/hub/marketing.
///
/// Buyer/seller segmentation uses Magento's NATIVE customer groups
/// (group_id), which is how a real marketplace tiers customers — reliably
/// present in every customer API response, unlike custom EAV attributes.
/// </summary>
public sealed class MagentoAdapter : ICommerceSourceAdapter
{
    private readonly HttpClient _http;
    private readonly MagentoOptions _options;
    private readonly ILogger<MagentoAdapter> _logger;

    public string SystemName => "magento";

    public MagentoAdapter(HttpClient http, MagentoOptions options, ILogger<MagentoAdapter> logger)
    {
        _http = http;
        _options = options;
        _logger = logger;

        _http.BaseAddress ??= new Uri(_options.BaseUrl.TrimEnd('/') + "/");
        _http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", _options.AccessToken);
    }

    public async Task<IReadOnlyList<CustomerProfile>> GetChangedProfilesAsync(
        DateTimeOffset since,
        CancellationToken cancellationToken = default)
    {
        var sinceUtc = since.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss");
        var query =
            "rest/V1/customers/search" +
            "?searchCriteria[filter_groups][0][filters][0][field]=updated_at" +
            $"&searchCriteria[filter_groups][0][filters][0][value]={Uri.EscapeDataString(sinceUtc)}" +
            "&searchCriteria[filter_groups][0][filters][0][condition_type]=gteq" +
            "&searchCriteria[pageSize]=100";

        using var resp = await _http.GetAsync(query, cancellationToken);
        var json = await resp.Content.ReadAsStringAsync(cancellationToken);

        if (!resp.IsSuccessStatusCode)
        {
            _logger.LogError("Magento customer search failed ({Status}): {Body}",
                resp.StatusCode, json);
            resp.EnsureSuccessStatusCode();
        }

        var profiles = new List<CustomerProfile>();
        using var doc = JsonDocument.Parse(json);

        if (!doc.RootElement.TryGetProperty("items", out var items))
            return profiles;

        foreach (var item in items.EnumerateArray())
        {
            var id = item.GetProperty("id").GetRawText().Trim('"');
            var email = item.GetProperty("email").GetString() ?? "";
            var firstName = item.TryGetProperty("firstname", out var fn) ? fn.GetString() : null;
            var lastName = item.TryGetProperty("lastname", out var ln) ? ln.GetString() : null;

            // Buyer/seller from native customer group.
            // BuyerGroupId (default 1 = General) → Buyer; any other group → Seller.
            var groupId = item.TryGetProperty("group_id", out var g) ? g.GetInt32() : _options.BuyerGroupId;
            var profileType = groupId == _options.BuyerGroupId
                ? ProfileType.Buyer
                : ProfileType.Seller;

            DateTimeOffset? updatedAt = null;
            if (item.TryGetProperty("updated_at", out var ua)
                && DateTimeOffset.TryParse(ua.GetString(), out var parsed))
                updatedAt = parsed;

            profiles.Add(new CustomerProfile
            {
                Email = email,
                FirstName = firstName,
                LastName = lastName,
                ProfileType = profileType,
                ExternalIds = new Dictionary<string, string> { ["magento"] = id },
                SourceSystem = SystemName,
                SourceUpdatedAt = updatedAt
            });
        }

        _logger.LogInformation("Magento adapter returning {Count} profile(s).", profiles.Count);
        return profiles;
    }
}