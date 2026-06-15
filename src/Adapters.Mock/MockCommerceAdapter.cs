using System.Text.Json;
using Core;
using Core.Ports;
using Microsoft.Extensions.Logging;

namespace Adapters.Mock;

/// <summary>
/// A source adapter that reads profiles from a local JSON file instead of a
/// live commerce API. This is the PLUGGABILITY PROOF: the orchestrator runs
/// identically whether this or the real Magento adapter is wired in. Flip one
/// config value and the whole pipeline works against mock data — perfect for
/// the demo and for running before Magento is up.
/// </summary>
public sealed class MockCommerceAdapter : ICommerceSourceAdapter
{
    private readonly string _filePath;
    private readonly ILogger<MockCommerceAdapter> _logger;

    public string SystemName => "mock";

    public MockCommerceAdapter(string filePath, ILogger<MockCommerceAdapter> logger)
    {
        _filePath = filePath;
        _logger = logger;
    }

    public async Task<IReadOnlyList<CustomerProfile>> GetChangedProfilesAsync(
        DateTimeOffset since,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_filePath))
        {
            _logger.LogWarning("Mock data file not found at {Path}.", _filePath);
            return Array.Empty<CustomerProfile>();
        }

        await using var stream = File.OpenRead(_filePath);
        var records = await JsonSerializer.DeserializeAsync<List<MockRecord>>(
            stream,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
            cancellationToken) ?? new();

        var profiles = records
            .Where(r => r.UpdatedAt >= since)
            .Select(r => new CustomerProfile
            {
                Email = r.Email,
                FirstName = r.FirstName,
                LastName = r.LastName,
                ProfileType = string.Equals(r.ProfileType, "seller", StringComparison.OrdinalIgnoreCase)
                    ? ProfileType.Seller
                    : ProfileType.Buyer,
                ExternalIds = new Dictionary<string, string> { ["mock"] = r.Id },
                SourceSystem = SystemName,
                SourceUpdatedAt = r.UpdatedAt
            })
            .ToList();

        _logger.LogInformation("Mock adapter returning {Count} profile(s).", profiles.Count);
        return profiles;
    }

    private sealed class MockRecord
    {
        public string Id { get; set; } = "";
        public string Email { get; set; } = "";
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public string ProfileType { get; set; } = "buyer";
        public DateTimeOffset UpdatedAt { get; set; }
    }
}