# Marketplace Customer Sync — Magento → D365 CE → Klaviyo

A pluggable, ports-and-adapters (hexagonal) integration engine that synchronises
marketplace buyers and sellers from a commerce platform into Dynamics 365 Customer
Engagement as the system of record, then projects marketing-relevant data into
Klaviyo to drive lifecycle email flows.

Built as a working proof of concept on **.NET 8 isolated Azure Functions**. The
commerce source is an **adapter, not a dependency** — swapping from a mock source to
live Magento is a single configuration value, with zero changes to the orchestrator,
the customer hub, or the marketing side.

---

## Why this shape

A venture studio spins up businesses on different stacks. An integration that is
hard-wired to one commerce platform becomes a liability the moment the next venture
picks a different one. So the design treats every external system as a replaceable
adapter behind a stable port, with a single canonical model at the centre that no
external schema is allowed to leak into.

The result: D365 is a **hub, not a hop**. N sources and N destinations integrate
through one canonical contract instead of N×N point-to-point links. Observability,
idempotency, and governance live in one place.

---

## Architecture

```
                        ┌──────────────────────────────────────────────┐
                        │                  CORE (hexagon)              │
                        │                                              │
   ┌──────────┐         │   ┌───────────────┐    ┌──────────────────┐  │        ┌──────────────┐
   │ Magento  │ ──────► │   │ ICommerce     │    │ CustomerProfile  │  │ ─────► │  Dataverse   │
   │ (source) │  adapter│   │ SourceAdapter │───►│ (canonical model)│  │ adapter│  D365 CE hub │
   └──────────┘         │   └───────────────┘    └──────────────────┘  │        └──────────────┘
                        │           ▲                      │           │               │
   ┌──────────┐         │           │              ┌───────▼────────┐  │               │ system of
   │  Mock    │ ──────► │   (swap via config)       │ SyncOrchestrator│ │               │ record
   │ (source) │  adapter│                          └───────┬────────┘  │               ▼
   └──────────┘         │                                  │           │        ┌──────────────┐
                        │                          ┌───────▼────────┐  │ adapter│   Klaviyo    │
                        │                          │ IMarketing     │──┼──────► │ lists +flows │
                        │                          │ PlatformAdapter│  │        └──────────────┘
                        │                          └────────────────┘  │
                        └──────────────────────────────────────────────┘
```

**Ports** are interfaces in `Core/Ports`. **Adapters** are implementations in their own
projects, each depending only on `Core`:

| Port | Responsibility | Adapters |
|------|----------------|----------|
| `ICommerceSourceAdapter` | Fetch changed customers since a watermark, map to canonical | `MagentoAdapter`, `MockCommerceAdapter` |
| `ICustomerHub` | Idempotent upsert into the system of record | `DataverseCustomerHub` (D365 CE) |
| `IMarketingPlatformAdapter` | Upsert profile, assign to audience | `KlaviyoAdapter` |

`Core` depends on nothing. Every arrow points inward.

---

## Data flow

1. **Source → canonical.** The commerce adapter queries changed customers and maps each
   into a `CustomerProfile` — the anti-corruption boundary. Magento's `group_id`,
   custom fields, and quirks stop here; nothing downstream knows Magento exists.
2. **Hub first (system of record).** The orchestrator upserts into D365 CE *before*
   touching marketing. D365 is authoritative; marketing is a projection of it.
3. **Idempotent upsert.** D365 contacts are keyed by an alternate key on the Magento
   customer id, so re-runs update rather than duplicate. Re-running the sync produces
   `created=False` on every line — same GUIDs, no duplicates.
4. **Marketing projection.** Only marketing-relevant fields go to Klaviyo (data
   minimisation). Buyers route to the Buyers list, sellers to the Sellers list, which
   trigger the corresponding welcome-email flows.
5. **Per-profile failure isolation.** Each profile is processed in its own try/catch.
   One bad record is counted and skipped; the batch continues.

---

## Buyer vs seller segmentation

Segmentation uses Magento's **native customer groups** (`group_id`), which is how a real
marketplace tiers customers — and which is reliably present in every customer API
response. The adapter maps the configured buyer group id to `Buyer` and any other group
to `Seller`. The mapping is configuration, not code:

```
Magento:BuyerGroupId = 1     # General = Buyer; any other group = Seller
```

This was a deliberate choice over a custom EAV attribute: customer groups are
first-class in the REST API, need no custom module to surface, and model the business
reality (buyer/seller are customer tiers) more honestly.

---

## Projects

```
MarketplaceSync.sln
├── src/Core                 # canonical model + ports + orchestrator (depends on nothing)
├── src/Adapters.Magento     # ICommerceSourceAdapter → Magento REST
├── src/Adapters.Mock        # ICommerceSourceAdapter → local JSON (proves pluggability)
├── src/Adapters.Klaviyo     # IMarketingPlatformAdapter → Klaviyo JSON:API
├── src/Dataverse            # ICustomerHub → D365 CE via ServiceClient
└── src/Functions            # Azure Functions host: DI wiring, Timer + HTTP triggers
```

---

## Configuration

`src/Functions/local.settings.json` (gitignored — see `local.settings.json.example`):

| Key | Purpose |
|-----|---------|
| `SourceAdapter` | `mock` or `magento` — the one value that swaps the commerce source |
| `Magento:BaseUrl` | Store base URL, e.g. `https://magento.test` |
| `Magento:AccessToken` | Bearer token for the REST API |
| `Magento:BuyerGroupId` | Customer group id treated as Buyer (default `1`) |
| `Dataverse:*` | D365 CE environment URL, client id/secret, tenant |
| `Klaviyo:*` | Private API key, Buyers list id, Sellers list id |

---

## Running it

Prerequisites: .NET 8 SDK (or 9, builds net8.0), Azure Functions Core Tools v4, a
reachable Magento with the REST API, a D365 CE / Dataverse environment, and a Klaviyo
account with two lists.

```bash
cd src/Functions
dotnet build
func start
```

Trigger a sync:

```bash
curl http://localhost:7071/api/ManualSync
```

Logs stream in the `func start` window. A successful run ends with
`Sync finished. Processed=N Failed=0`.

> The `TimerSync` function needs the Azurite storage emulator for its CRON schedule;
> it is irrelevant to the HTTP-triggered demo. Start `azurite` in a side terminal only
> if you want the scheduled trigger active.

---

## Demo script (the five-minute walkthrough)

1. **Show the architecture.** `Core` depends on nothing; adapters depend on `Core`;
   every arrow points inward. The canonical `CustomerProfile` is the anti-corruption
   boundary.
2. **Prove pluggability live.** With `SourceAdapter=mock`, run the sync — three mock
   customers flow to D365 and Klaviyo. Change one config value to `magento`, restart,
   run again — the *same pipeline* now pulls live Magento customers. The orchestrator,
   hub, and marketing adapter did not change.
3. **Show the typed routing.** In the logs, `(Buyer)` and `(Seller)` land in different
   Klaviyo lists. Open Klaviyo: Aisha in Buyers, Omar in Sellers.
4. **Show the hub.** Open D365 Contacts: each customer is a contact with profile type
   and the Magento customer id stamped on it.
5. **Prove idempotency.** Run the sync a second time. Every D365 line reports
   `created=False` with identical GUIDs — the alternate-key upsert, not duplication.

---

## Production hardening (what changes beyond the POC)

- **Watermark persistence.** The POC uses a fixed lookback; production persists the
  last-synced timestamp (e.g. in table storage) for true incremental sync.
- **Least-privilege API access.** The demo used an admin token. Production uses a
  Magento integration scoped to exactly `Magento_Customer::customer` — no more.
- **TLS validation.** The local self-signed `magento.test` certificate is accepted via
  a handler callback that exists only for the POC; against a real endpoint with a valid
  certificate it is removed.
- **Secrets.** Tokens and client secrets move from `local.settings.json` to Key Vault /
  managed identity.
- **Resilience.** Add retry-with-backoff (Polly) around each external call and a
  dead-letter path for profiles that exhaust retries.
- **Throughput.** Page through `customers/search` for large catalogues and consider
  batching the Klaviyo and Dataverse calls.

---

## Design talking points

- **Canonical model as anti-corruption layer** — no external schema reaches the core.
- **Ports as interfaces, adapters as implementations** — testable, swappable, isolated.
- **Config-driven adapter swap** — the mock adapter is not throwaway; it is the live
  proof that the commerce platform is replaceable.
- **Hub, not hop** — D365 as the convergence point turns N×N integrations into N.
- **Idempotency by construction** — alternate-key upsert plus email-keyed Klaviyo
  import make re-runs safe.
- **Hub before marketing** — system of record is written first; marketing is a
  projection, never the source of truth.