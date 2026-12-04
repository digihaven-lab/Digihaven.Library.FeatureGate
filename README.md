# Digihaven.Library.FeatureGate

[![Release](https://github.com/digihaven-lab/Digihaven.Library.FeatureGate/actions/workflows/release.yml/badge.svg)](https://github.com/digihaven-lab/Digihaven.Library.FeatureGate/actions/workflows/release.yml)
[![NuGet](https://img.shields.io/nuget/v/Digihaven.Library.FeatureGate)](https://www.nuget.org/packages/Digihaven.Library.FeatureGate)
[![Licence: PolyForm Small Business 1.0.0](https://img.shields.io/badge/licence-PolyForm%20Small%20Business%201.0.0-blue)](https://github.com/digihaven-lab/Digihaven.Library.FeatureGate/blob/HEAD/LICENSE.md)
![.NET 9 | 10](https://img.shields.io/badge/.NET-9.0%20%7C%2010.0-512BD4)

Feature gates declared in `appsettings.json`, read through a singleton `IFeatureGate`.

- **Boolean**: a fixed on/off value.
- **Percentage**: enabled for N% of calls, with a new random roll on every call.
- **Ranged**: weighted buckets that sum to 100, returning a 1-based bucket picked at random on every call.
- **StickyPercentage** / **StickyRanged**: the same, but the answer depends on a key you pass (a user id, a tenant...):
  the same key always gets the same answer, on every instance and after every restart.
- **Selector** / **StringSelector**: a fixed integer or string.
- **ScheduledSelector** / **ScheduledStringSelector**: a value chosen by UTC time windows, with a mandatory default.
- Optional **remote override** per feature, from HTTP or a database (both built in), or from your own provider. If it
  fails, the appsettings value is used.
- HTTP calls go through `IHttpClientFactory`: add your own **message handlers** (authentication, API key, tracing...),
  with **several named clients** when features call different servers.
- Optional **owner and expiry date** per feature: after `ExpiresOn`, the feature returns its `ExpiredValue` and a
  warning reminds you to remove it.
- Hot reload through `IOptionsMonitor`, optional polling, and an optional health check, all configured in appsettings.
- ASP.NET Core: `[FeatureGate("Name")]` on controllers and `.RequireFeature("Name")` on minimal APIs
  (`Digihaven.Library.FeatureGate.AspNetCore` package).

Licensed under
the [PolyForm Small Business License 1.0.0](https://github.com/digihaven-lab/Digihaven.Library.FeatureGate/blob/HEAD/LICENSE.md):
free for individuals and small organisations; larger organisations need a commercial licence (see [Licence](#licence)).

## Installation

**Requirements**: .NET 9 or .NET 10. The package depends only on `Microsoft.Extensions.*` packages, which are installed
automatically. For the `Database` source, also add the ADO.NET provider of your database (`Microsoft.Data.SqlClient`,
`Npgsql`, `MySqlConnector`, `Microsoft.Data.Sqlite`...).

The packages are published on [nuget.org](https://www.nuget.org/packages/Digihaven.Library.FeatureGate):

```
dotnet add package Digihaven.Library.FeatureGate
```

| Package                                    | Content                                                                                                                        |
|--------------------------------------------|--------------------------------------------------------------------------------------------------------------------------------|
| `Digihaven.Library.FeatureGate`            | The feature gate: `AddFeatureGate`, `IFeatureGate`, remote sources, polling, health check                                      |
| `Digihaven.Library.FeatureGate.AspNetCore` | `[FeatureGate("Name")]` and `.RequireFeature("Name")` for ASP.NET Core (see [Gating endpoints](#aspnet-core-gating-endpoints)) |
| `Digihaven.Library.FeatureGate.Testing`    | `InMemoryFeatureGate` for your tests (see [Testing](#testing-code-that-uses-the-feature-gate))                                 |

The three packages always share the same version: the extensions depend on the main package at exactly their version.

## Quick start

```csharp
using Digihaven.Library.FeatureGate.Application.Ports.Driving;   // IFeatureGate
using Digihaven.Library.FeatureGate.DependencyInjection;          // AddFeatureGate

builder.Services.AddFeatureGate(builder.Configuration);

app.MapGet("/checkout", (IFeatureGate gate) =>
    gate.IsEnabled("NewCheckout") ? "new" : "legacy");
```

`AddFeatureGate` lives in `Digihaven.Library.FeatureGate.DependencyInjection`, like `FeatureGateBuilder` and
`FeatureGateHttpHandlers`. The registration examples below assume that `using`.

Remote values (HTTP, database, custom) need a host: see [Remote override](#remote-override).

## appsettings

Everything lives under `FeatureGate`. Feature names are the keys under `FeatureGate:Features`, and they are
case-insensitive.

```json
{
  "ConnectionStrings": {
    "FeatureGate": "Server=db.example.com;Database=Flags;",
    "Logistics":   "Server=logistics.example.com;Database=Logistics;"
  },
  "FeatureGate": {
    "Settings": {
      "Polling":     { "Enabled": true, "Interval": "00:00:30", "Timeout": "00:00:05" },
      "HealthCheck": { "Enabled": true, "MaxStaleness": "00:05:00" },
      "Http":        { "BaseUrl": "https://config.example.com/features" },
      "Database":    { "ConnectionStringName": "FeatureGate" }
    },
    "Features": {
      "NewCheckout": { "Type": "Boolean", "Value": true, "Description": "New checkout flow" },
      "OldCheckout": {
        "Type": "Boolean", "Value": true,
        "Owner": "team-checkout", "ExpiresOn": "2027-03-01T00:00:00Z", "ExpiredValue": false
      },
      "BetaUi":      { "Type": "Percentage", "Value": 25 },
      "Pricing":     { "Type": "Ranged", "Value": [10, 60, 30] },
      "NewSearch":   { "Type": "StickyPercentage", "Value": 20 },
      "Layout":      { "Type": "StickyRanged", "Value": [50, 25, 25] },
      "ApiVersion":  { "Type": "Selector", "Value": 2 },
      "Theme":       { "Type": "StringSelector", "Value": "dark" },
      "Campaign": {
        "Type": "ScheduledSelector",
        "Default": 0,
        "Schedule": [
          { "From": "2026-12-01T00:00:00Z", "To": "2026-12-24T00:00:00Z", "Value": 1 },
          { "From": "2026-12-24T00:00:00Z", "To": "2027-01-01T00:00:00Z", "Value": 2 },
          { "From": "2027-01-01T00:00:00Z", "Value": 3 }
        ]
      },
      "Banner": {
        "Type": "ScheduledStringSelector",
        "Default": "none",
        "Schedule": [ { "From": "2026-12-01T00:00:00Z", "To": "2026-12-26T00:00:00Z", "Value": "christmas" } ]
      },
      "Search": {
        "Type": "Selector", "Value": 1,
        "Remote": { "Source": "Http", "Key": "search-version" },
        "Settings": { "Polling": { "Interval": "00:00:05" } }
      },
      "Delivery": {
        "Type": "StringSelector", "Value": "standard",
        "Remote": { "Source": "Http", "Key": "delivery" },
        "Settings": { "Http": { "BaseUrl": "https://partner.example.com/flags", "Client": "Partner" } }
      },
      "Layout": {
        "Type": "StringSelector", "Value": "classic",
        "Remote": { "Source": "Database", "Key": "layout" }
      },
      "Shipping": {
        "Type": "Ranged", "Value": [50, 50],
        "Remote": { "Source": "Database", "Key": "shipping" },
        "Settings": {
          "Database": {
            "ConnectionStringName": "Logistics",
            "Query": "SELECT Json FROM Flags WHERE Name = @Key"
          }
        }
      }
    }
  }
}
```

In this example:

- `Search` is read from HTTP (`GET https://config.example.com/features/search-version`) with the **default** HTTP
  client.
- `Delivery` is read from another server (`GET https://partner.example.com/flags/delivery`) with the **`Partner`** HTTP
  client, which has its own message handlers.
- `Layout` is read from the database through the global connection, using the default query, which reads the row whose
  `FeatureKey` is `layout`.
- `Shipping` overrides both: it uses the `Logistics` connection and its own query.
- Keep passwords out of this file. Put the connection strings in user-secrets, environment variables or a vault.
- The `Database` source and the HTTP clients are declared at registration:

```csharp
builder.Services.AddFeatureGate(builder.Configuration)
    .AddDatabaseProvider(SqlClientFactory.Instance)                         // the ADO.NET factory of your database
    .AddHttpClient(handlers => handlers.Add<ApiKeyHandler>())               // default client: Search
    .AddHttpClient("Partner", handlers => handlers.Add<PartnerAuthHandler>()); // Partner client: Delivery
```

See [HTTP clients and message handlers](#http-clients-and-message-handlers).

## Reading features

| Method                                 | Feature types                                                                                              |
|----------------------------------------|------------------------------------------------------------------------------------------------------------|
| `bool IsEnabled(name)`                 | Boolean, Percentage                                                                                        |
| `bool IsEnabled(name, key)`            | Boolean, Percentage, StickyPercentage (the key is ignored by the other types)                              |
| `int GetSelector(name)`                | Selector, Ranged (1-based bucket), ScheduledSelector                                                       |
| `int GetSelector(name, key)`           | Selector, Ranged, StickyRanged (1-based bucket), ScheduledSelector (the key is ignored by the other types) |
| `string GetStringSelector(name)`       | StringSelector, ScheduledStringSelector                                                                    |
| `string? GetDescription(name)`         | any                                                                                                        |
| `FeatureDetails GetDetails(name)`      | any: why the feature returns what it returns (see below)                                                   |
| `IReadOnlyCollection<string> Features` | names of every declared feature                                                                            |
| `event Changed`                        | raised when features change (see below)                                                                    |

Reading an undeclared feature, or calling a method that doesn't match the feature's type, throws `FeatureGateException`.
The message tells you which method to use instead.

## ASP.NET Core: gating endpoints

The **`Digihaven.Library.FeatureGate.AspNetCore`** package lets an endpoint run only when features are enabled.
Otherwise the request gets a `404`, as if the endpoint didn't exist.

```
dotnet add package Digihaven.Library.FeatureGate.AspNetCore
```

```csharp
// Minimal APIs: one endpoint, or every endpoint of a group
app.MapPost("/checkout", Checkout).RequireFeature("NewCheckout");
app.MapGroup("/beta").RequireFeature("BetaUi");

// Controllers and actions
[FeatureGate("NewCheckout")]
public sealed class CheckoutController : ControllerBase { ... }
```

- Every listed feature must be enabled (`[FeatureGate("A", "B")]`), and several attributes all apply.
- Only boolean features can gate an endpoint: `Boolean`, `Percentage` and `StickyPercentage`. Another type, or an
  undeclared name, throws `FeatureGateException` (a `500`), as `IsEnabled` would.
- The MVC attribute runs before model binding, so a disabled endpoint answers `404` even for an invalid request body.
- For **sticky** features, tell the package where the key of a request comes from. Without a key, a sticky feature
  counts as disabled (logged at `Debug`, EventId `1101`):

```csharp
builder.Services.AddFeatureGateAspNetCore(options =>
{
    options.KeyResolver = context => context.User.FindFirstValue(ClaimTypes.NameIdentifier);
    options.DisabledStatusCode = StatusCodes.Status404NotFound;   // the default
});
```

`AddFeatureGateAspNetCore` is optional: without it, there is no key and a disabled feature answers `404`.

## Inspecting a feature and reacting to changes

`GetDetails(name)` explains the current value of a feature, which is useful for a diagnostics endpoint or a log line:

| Property                                            | Content                                                                                              |
|-----------------------------------------------------|------------------------------------------------------------------------------------------------------|
| `Name`, `Type`, `Description`, `Owner`, `ExpiresOn` | the declaration                                                                                      |
| `ValueSource`                                       | `Appsettings`, `Remote` (latest refresh), `LastKnownGood` (kept after failed refreshes) or `Expired` |
| `IsExpired`                                         | `ValueSource == Expired`                                                                             |
| `RemoteSource`, `RemoteKey`                         | the `Remote` block, or null                                                                          |
| `RemoteValueReceivedAt`                             | when the remote value currently applied was received                                                 |
| `LastSuccessfulRefresh`                             | the last successful refresh ("no value" counts as a success)                                         |
| `LastFailedRefresh`, `LastRefreshError`             | the last failure since the last success, and its message                                             |

```csharp
app.MapGet("/features/{name}", (string name, IFeatureGate gate) => gate.GetDetails(name));
```

`Type` and `ValueSource` are enums: add a `JsonStringEnumConverter` to your JSON options to get `"Remote"` rather than
`1`.

The `Changed` event tells you that one or more features changed, so you can drop a cache or log the change:

```csharp
featureGate.Changed += (_, args) => logger.LogInformation("Features changed: {Features}", string.Join(", ", args.Features));
```

- It is raised for a hot reload (only the features whose declaration changed), a remote value applied, changed or
  dropped, a last known good value that expired, and a feature reaching its `ExpiresOn`.
- A remote refresh that returns the same value raises nothing.
- It runs on the thread that made the change (the configuration reload thread, the polling service, or the reader that
  noticed an expiry). Keep handlers short. A handler that throws is logged (EventId `1006`) and doesn't stop the other
  handlers.

## Sticky rollouts (same answer for the same user)

`Percentage` and `Ranged` roll again on **every call**: the same user can see the new checkout on one page and the old
one on the next. To roll out per user, per tenant or per device, use the sticky types and pass the key:

```csharp
if (featureGate.IsEnabled("NewSearch", user.Id))           // StickyPercentage: 20% of users, always the same ones
{
    ...
}

var layout = featureGate.GetSelector("Layout", tenant.Id);  // StickyRanged [50, 25, 25]: 1, 2 or 3, fixed per tenant
```

- The answer depends only on the feature name (case-insensitive) and the key (case-sensitive). It is the same on every
  instance, after a restart, and in every version of the library.
- Raising a percentage (20 → 40) keeps every key that was already enabled and adds new ones; lowering it removes keys
  without adding any. Changing `StickyRanged` weights moves only the keys near the changed boundaries.
- Two sticky features with the same percentage don't select the same keys: the feature name is part of the hash.
- A sticky feature read **without** a key throws `FeatureGateException`. The other types accept a key and ignore it, so
  you can always pass one.
- Remote overrides, hot reload and expiry work as for the other types (an expired sticky feature returns its
  `ExpiredValue`, with or without a key).

## Scheduled features

- Dates must be **UTC** in ISO 8601 with a `Z` suffix, e.g. `2026-12-01T00:00:00Z`. Date-only values, local times and
  offsets are rejected.
- A window runs from `From` (inclusive) up to `To` (exclusive).
- Only the **last** window can leave out `To`. It then applies from `From` onwards.
- `Default` is mandatory. It applies before the first window, in gaps between windows, and after a last window that has
  a `To`.
- Windows must not overlap. Their order in the file doesn't matter.

## Owner and expiry date

Feature flags tend to stay in the code long after they were needed. Any feature can declare who owns it and when it
should be gone:

```json
"OldCheckout": {
  "Type": "Boolean", "Value": true,
  "Owner": "team-checkout",
  "ExpiresOn": "2027-03-01T00:00:00Z",
  "ExpiredValue": false
}
```

- `Owner` is free text, for people reading the configuration and in `GetDetails`.
- `ExpiresOn` is a UTC date with a `Z` suffix, like the schedule dates. From that instant on, the feature returns
  `ExpiredValue`:
    - the appsettings `Value` and any remote value are ignored;
    - `Percentage` and `Ranged` stop rolling: `ExpiredValue` is fixed.
- `ExpiredValue` is the value **returned** after expiry, so its shape follows the read method:
    - `true`/`false` for `Boolean` and `Percentage`;
    - an integer for `Selector` and `ScheduledSelector`, and a bucket between 1 and the number of weights for `Ranged`;
    - a string for `StringSelector` and `ScheduledStringSelector`.
- `ExpiredValue` is required with `ExpiresOn`, except for scheduled types, which fall back to their `Default`.
  `ExpiredValue` without `ExpiresOn` is an error.
- When a feature expires, a warning is logged once (EventId `1005`, see [Logging](#logging)): remove the feature from
  the code, then from the configuration.

## Several features of the same type

Any number of features can share a type: two `ScheduledSelector` features, three `Percentage` features, and so on. They
are fully independent:

- each has its own value or schedule;
- each `Percentage` or `Ranged` call draws its own random roll;
- each has its own `Remote`, `Settings` and polling interval.

A feature has exactly **one** `Schedule`. To run two schedules, declare two features (for example `Campaign` and
`Promo`).

Names are unique and case-insensitive. `Campaign` and `campaign` in the same file is a duplicate key, and the host fails
to start.

## Overriding a feature per environment

.NET merges configuration sources (`appsettings.json`, `appsettings.Production.json`, environment variables...) **key by
key**, and arrays **index by index**, before the library reads them. Overriding only part of an array gives a mix of
both files:

| `appsettings.json`               | `appsettings.Production.json` | What the feature gate sees                      |
|----------------------------------|-------------------------------|-------------------------------------------------|
| `"Schedule": [ w1, w2, w3 ]`     | `"Schedule": [ x1 ]`          | `[ x1, w2, w3 ]`                                |
| `"Value": [10, 60, 30]` (Ranged) | `"Value": [50, 50]`           | `[50, 50, 30]`, rejected because it sums to 130 |

When you override an array in another source, redeclare **every** entry with the same count, or keep the array in a
single file. For values that change at runtime, a remote source is a better fit.

## Settings: global, then per feature

`FeatureGate:Settings` holds the global settings. Any feature can override them in its own `Settings` block. Each
property is resolved separately, in this order:

1. the feature's `Settings`
2. the global `FeatureGate:Settings`
3. the library defaults

Values replace each other, they never add up. In the example above, `Search` polls every 5 seconds and keeps the global
`Enabled` and `Timeout`.

One exception: `Database:ConnectionString` and `Database:ConnectionStringName` count as a single property, "the
connection". A level that sets either one replaces the whole connection of the level below, and setting both at the same
level is a validation error.

| Setting                         | Default                                                                                                                        |
|---------------------------------|--------------------------------------------------------------------------------------------------------------------------------|
| `Polling:Enabled`               | `false`                                                                                                                        |
| `Polling:Interval`              | `00:01:00`                                                                                                                     |
| `Polling:Timeout`               | `00:00:10`                                                                                                                     |
| `Polling:Jitter`                | `10` (percent: each wait is randomly shortened by up to 10%)                                                                   |
| `Polling:MaxBackoff`            | `00:05:00` (longest wait after consecutive failures)                                                                           |
| `HealthCheck:Enabled`           | `false`                                                                                                                        |
| `HealthCheck:MaxStaleness`      | `00:05:00`                                                                                                                     |
| `Http:BaseUrl`                  | none (required for `Source: Http`)                                                                                             |
| `Http:Client`                   | none: the default HTTP client (see [HTTP clients and message handlers](#http-clients-and-message-handlers))                    |
| `Database:ConnectionStringName` | none (a key of `ConnectionStrings`; this or `ConnectionString` is required for `Source: Database`)                             |
| `Database:ConnectionString`     | none (inline alternative to `ConnectionStringName`)                                                                            |
| `Database:Query`                | `SELECT Value FROM FeatureGateValues WHERE FeatureKey = @Key`                                                                  |
| `Fallback:LastKnownGoodMaxAge`  | none: after a failed refresh, the appsettings value applies at once (see [Fallback](#fallback-appsettings-or-last-known-good)) |

## Remote override

A feature opts in with `"Remote": { "Source": "...", "Key": "..." }`. Its type always comes from appsettings; the remote
source only supplies the value, as JSON in the shape of that type:

| Type           | Payload                                                                          |
|----------------|----------------------------------------------------------------------------------|
| Boolean        | `true`                                                                           |
| Percentage     | `25`                                                                             |
| Ranged         | `[10, 60, 30]`                                                                   |
| Selector       | `2`                                                                              |
| StringSelector | `"dark"`                                                                         |
| Scheduled      | `{ "Default": 0, "Schedule": [ { "From": "...Z", "To": "...Z", "Value": 1 } ] }` |

- **Built-in `Database` provider**: runs one query per feature. See below.
- **Built-in `Http` provider**: sends one `GET {BaseUrl}/{Key}` per feature. A `404` means the source has no value, so
  appsettings applies.
- **Fallback**: any failure (an exception, a non-success status, a timeout, malformed JSON, or a value that breaks the
  rules) is logged as a warning, and the **appsettings value** is used, unless the feature keeps its last good remote
  value (see below). Nothing is thrown to the caller.
- **Polling**: every remote feature is fetched once when the host starts. After that, only features whose effective
  `Polling:Enabled` is `true` are refreshed, each on its own interval.
    - **Jitter**: each wait is randomly shortened by up to `Polling:Jitter` percent (10% by default, 0 to 50), so that
      many instances started together don't all call the source at the same moment. A wait is never longer than
      `Interval`.
    - **Backoff**: after consecutive failures, the wait doubles (`Interval` x 2, x 4...) up to `Polling:MaxBackoff` (5
      minutes by default), so that a struggling source isn't hammered. The first success restores `Interval`. Keep
      `HealthCheck:MaxStaleness` above `MaxBackoff` if you don't want the health check to report every outage.
- **A host is required for remote values.** Fetching runs in a hosted service, so it needs ASP.NET Core or the generic
  host (`Host.CreateApplicationBuilder`). Without a host (a plain `ServiceCollection`, or a console app without the
  generic host), remote sources are **never called, not even once**: only the appsettings values are served.

### Fallback: appsettings or last known good

By default, a failed refresh drops the remote value at once and the appsettings value applies. That is risky for a kill
switch: if `NewCheckout` is `true` in appsettings and turned off remotely, one timeout of the flag server turns it back
on.

Set `Fallback:LastKnownGoodMaxAge` (globally or per feature) to keep the last good remote value for a while instead:

```json
"FeatureGate": {
  "Settings": { "Fallback": { "LastKnownGoodMaxAge": "00:30:00" } }
}
```

- After a failed refresh, the last remote value is kept if it was **received** less than `LastKnownGoodMaxAge` ago. The
  failure is still logged (EventId `1003` instead of `1002`) and the health check still sees the feature as not
  refreshed.
- Once the value is older than `LastKnownGoodMaxAge` and the source still fails, it is dropped and the appsettings value
  applies. This is checked about every second while the host runs.
- A successful refresh always wins: a new value replaces it, and "no value" (HTTP `404`, no database row) drops it.
- Without a previous good value (for example when the very first fetch fails), the appsettings value applies.
- The setting can't be removed for one feature once set globally; it can only be shortened or lengthened.

### Built-in `Database` provider (ADO.NET, any database)

Register the ADO.NET factory of your database. The library itself has no database dependency.

```csharp
builder.Services.AddFeatureGate(builder.Configuration)
    .AddDatabaseProvider(SqlClientFactory.Instance);   // or NpgsqlFactory.Instance, MySqlConnectorFactory.Instance, SqliteFactory.Instance...
```

```json
{
  "ConnectionStrings": { "FeatureGate": "Server=...;Database=...;" },
  "FeatureGate": {
    "Settings": {
      "Database": { "ConnectionStringName": "FeatureGate" }
    },
    "Features": {
      "Search": { "Type": "Selector", "Value": 1, "Remote": { "Source": "Database", "Key": "search-version" } }
    }
  }
}
```

```sql
CREATE TABLE FeatureGateValues (FeatureKey VARCHAR(200) PRIMARY KEY, Value VARCHAR(4000) NULL);
INSERT INTO FeatureGateValues VALUES ('search-version', '2');
```

- **One query per feature.** `Database:Query` runs with `Remote:Key` bound to a parameter named `Key`. The key is never
  concatenated into the SQL. The default query is `SELECT Value FROM FeatureGateValues WHERE FeatureKey = @Key`. Change
  it to match your schema or your database's parameter syntax, globally or per feature.
- **Result**: the first column of the first row.
    - Text is the JSON payload, exactly as with HTTP (see the payload table above). Store `"dark"` with the quotes for a
      string.
    - Another scalar (`int`, `decimal`, `bit`) is converted to JSON.
    - No row, or `NULL`, means the source has no value, so appsettings applies. Like the HTTP `404`, it counts as a
      successful refresh.
- **Connection**: use `ConnectionStringName` (a key of `ConnectionStrings`, so secrets stay in user-secrets or
  environment variables) or an inline `ConnectionString`.
    - The name is checked at startup.
    - It is resolved at every fetch, so a rotated connection string is picked up.
- **Lifecycle**: one connection is opened and disposed per fetch, and ADO.NET pooling reuses it. The fetch is cancelled
  after `Polling:Timeout`.
- Only one database factory can be registered. To read from two different database engines, write your own provider for
  the second one.

### Your own provider (a cache or a vendor SDK, for example)

```csharp
public sealed class RedisFeatureProvider(IConnectionMultiplexer redis) : IFeatureValueProvider
{
    public string Name => "Redis";   // matched against "Remote:Source"

    public async Task<string?> FetchAsync(RemoteValueRequest request, CancellationToken ct) =>
        await redis.GetDatabase().StringGetAsync($"flags:{request.Key}");   // null: use appsettings
}

builder.Services.AddFeatureGate(builder.Configuration)
    .AddRemoteProvider<RedisFeatureProvider>();
```

Don't name your provider `Http` or `Database`: those names are taken by the built-in providers.

#### Calling an HTTP API with your own logic

The `Http` source always sends `GET {BaseUrl}/{Key}`. For anything else (POST, another URL pattern, unwrapping a
response envelope...), write a provider that injects **`IHttpClientFactory`** and uses a client of your application:

```csharp
public sealed class PartnerApiProvider(IHttpClientFactory factory) : IFeatureValueProvider
{
    public string Name => "PartnerApi";

    public async Task<string?> FetchAsync(RemoteValueRequest request, CancellationToken ct)
    {
        var client = factory.CreateClient("PartnerApi");           // your client, with its own handlers
        var flag = await client.GetFromJsonAsync<PartnerFlag>($"v2/flags?name={Uri.EscapeDataString(request.Key)}", ct);
        return flag?.Json;                                          // null: use appsettings
    }
}

builder.Services.AddHttpClient("PartnerApi", c => c.BaseAddress = new("https://partner.example.com/"))
    .AddHttpMessageHandler<PartnerAuthHandler>();
builder.Services.AddFeatureGate(builder.Configuration)
    .AddRemoteProvider<PartnerApiProvider>();
```

- Inject `IHttpClientFactory`, **not a typed `HttpClient`**. Providers are singletons, so an injected `HttpClient` would
  be kept for the whole life of the application: its handlers would never be renewed, and it would miss DNS changes.
- Typed clients are not supported by the built-in `Http` source: it has no call logic for a typed client to replace. Use
  a custom provider like the one above.

### HTTP clients and message handlers

The `Http` source sends its requests through `IHttpClientFactory`. You can add your own `DelegatingHandler`s
(authentication, API key, tracing, retry...) and declare **several clients** when features call servers that need
different handlers.

#### One call per client

**All** the handlers of a client are declared in **its single `AddHttpClient` call**, in pipeline order: the first `Add`
is the outermost handler.

```csharp
builder.Services.AddFeatureGate(builder.Configuration)
    .AddHttpClient(handlers => handlers                  // the default client
        .Add<ApiKeyHandler>()                            // resolved from DI (registered as transient if needed)
        .Add(sp => new TracingHandler("feature-gate"))); // or built explicitly, a new instance on each call
```

```csharp
public sealed class ApiKeyHandler(IConfiguration configuration) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        request.Headers.Add("X-Api-Key", configuration["Flags:ApiKey"]);
        return base.SendAsync(request, ct);
    }
}
```

- Without any `AddHttpClient(handlers => ...)`, the default client still exists, **without handlers**.
- Declaring the same client twice throws `InvalidOperationException`. A client's handlers are always found in one place.

#### Several named clients

```csharp
builder.Services.AddFeatureGate(builder.Configuration)
    .AddHttpClient(handlers => handlers.Add<ApiKeyHandler>())
    .AddHttpClient("Partner", handlers => handlers
        .Add<PartnerAuthHandler>()
        .Add<TracingHandler>())
    .AddHttpClient("Logistics", handlers => handlers.Add<LogisticsAuthHandler>());
```

```json
"Delivery": { ..., "Remote": { "Source": "Http", "Key": "delivery" },
              "Settings": { "Http": { "BaseUrl": "https://partner.example.com/flags", "Client": "Partner" } } }
```

- A feature chooses a client with `Http:Client`, in its own `Settings` or globally in `FeatureGate:Settings` (feature
  first, then global, then the default client).
- Several features can share a client. A global `Http:Client` switches every `Http` feature that doesn't choose its own.
- Named clients **don't inherit** the default client's handlers: each client has exactly the handlers declared in its
  call.
- Names are case-insensitive. A feature that names an undeclared client stops the host at startup.

#### More than handlers: the `configure` callback

The optional `configure` callback receives the client's `IHttpClientBuilder`, for anything else: a resilience pipeline,
a primary handler, `HttpClient` settings...

```csharp
builder.Services.AddFeatureGate(builder.Configuration)
    .AddHttpClient(
        "Partner",
        handlers => handlers.Add<PartnerAuthHandler>(),
        configure: client => client.AddStandardResilienceHandler());   // Microsoft.Extensions.Http.Resilience, referenced by your app
```

`configure` runs **after** the handler list, so anything it adds runs **inside** the listed handlers (closer to the
network).

#### Reusing a client of your application

When your application already registers a client for that server, with its handlers, reuse it as is:

```csharp
builder.Services.AddHttpClient("Payments").AddHttpMessageHandler<PaymentsAuthHandler>();   // your application's client

builder.Services.AddFeatureGate(builder.Configuration)
    .UseExistingHttpClient("Payments");                                                    // used as is by the feature gate
```

```json
"Settings": { "Http": { "BaseUrl": "https://payments.example.com/flags", "Client": "Payments" } }
```

- The feature gate adds **nothing** to that client: no handler and no configuration.
- Spell the name exactly as your application does.
- A name is either declared by the feature gate (`AddHttpClient`) or reused (`UseExistingHttpClient`), never both: the
  second declaration throws.
- The library checks that the name was declared with `UseExistingHttpClient`. It can't check that your application
  really configured a client with that name.
- The URL always comes from `Http:BaseUrl`, so the client's `BaseAddress` is ignored.

#### Rules

- **Order**: the order of the `Add` calls, the first one being the outermost. Handlers added by `configure` come after
  (inside) them.
- **Lifetime**: `IHttpClientFactory` pools and renews handlers. They must not be singletons, and they must not keep
  scoped state. `Add<T>()` registers `T` as transient when it isn't registered yet.
- **Timeout**: `Polling:Timeout` cancels the whole call, handlers included.
- **Failures**: a handler that throws is a remote failure like any other. A warning is logged and the appsettings value
  applies.
- The library's own clients use prefixed `IHttpClientFactory` names (`Digihaven.Library.FeatureGate`,
  `Digihaven.Library.FeatureGate:Partner`), so they can't collide with your application's clients.

## Health check

The `FeatureGate` health check is registered only if at least one remote feature has an effective `HealthCheck:Enabled`
of `true`, and it checks only those features. It returns **Degraded**, never Unhealthy, when one of them hasn't
refreshed successfully within its `MaxStaleness`. The appsettings value is still served in that case. Its data lists the
last successful refresh of each checked feature.

```csharp
builder.Services.AddHealthChecks();   // needed when no feature enables the FeatureGate check: MapHealthChecks requires it

app.MapHealthChecks("/health");

// Only the feature gate, e.g. for a dedicated probe: the check is tagged "featuregate".
app.MapHealthChecks("/health/featuregate", new HealthCheckOptions { Predicate = check => check.Tags.Contains("featuregate") });
```

| Property       | Value                                               |
|----------------|-----------------------------------------------------|
| Name           | `FeatureGate`                                       |
| Tag            | `featuregate`                                       |
| Failure status | `Degraded` (never `Unhealthy`)                      |
| Data           | the last successful refresh of each checked feature |

## Logging

The library logs through `ILogger`. If logging isn't registered, nothing is written. Every message starts with
`FeatureGate:`.

Each message has a stable `EventId` (number and name), so alerts and filters can rely on it rather than on the text.

| EventId                         | Level     | When                                                                                | Message                                                                                                                                 |
|---------------------------------|-----------|-------------------------------------------------------------------------------------|-----------------------------------------------------------------------------------------------------------------------------------------|
| `1001` `RemoteRefreshSucceeded` | `Debug`   | a remote refresh succeeded                                                          | `FeatureGate: remote refresh of '{Feature}' from '{Source}' succeeded (remote value applied / no remote value, appsettings applies).`   |
| `1002` `RemoteRefreshFailed`    | `Warning` | a remote refresh failed (with the exception)                                        | `FeatureGate: remote refresh of '{Feature}' from '{Source}' failed; the appsettings value applies.`                                     |
| `1003` `LastKnownGoodKept`      | `Warning` | a remote refresh failed and the last good remote value is kept (with the exception) | `FeatureGate: remote refresh of '{Feature}' from '{Source}' failed; the last remote value, received at {FetchedAt}, is kept.`           |
| `1004` `CatalogReloadRejected`  | `Error`   | a hot reload produced an invalid configuration (with the exception)                 | `FeatureGate: the reloaded configuration is invalid and was ignored; the previous configuration stays active.`                          |
| `1005` `FeatureExpired`         | `Warning` | a feature passed its `ExpiresOn` date (once per date)                               | `FeatureGate: feature '{Feature}' expired on {ExpiresOn}; its ExpiredValue is returned. Remove it from the code and the configuration.` |
| `1006` `ChangedHandlerFailed`   | `Error`   | a handler of `IFeatureGate.Changed` threw (with the exception)                      | `FeatureGate: a handler of IFeatureGate.Changed threw; the other handlers still ran.`                                                   |

The category is `Digihaven.Library.FeatureGate.Adapters.Driven.Diagnostics.LoggingFeatureGateDiagnostics`. You can
filter on its prefix:

```json
"Logging": { "LogLevel": { "Digihaven.Library.FeatureGate": "Debug" } }
```

An invalid configuration at **startup** is not logged: it throws `InvalidFeatureDefinitionException` and stops the host.

## Metrics and tracing

The library publishes metrics and traces with the .NET built-in APIs, under the name **`Digihaven.Library.FeatureGate`**
(meter and activity source). Nothing is recorded unless you listen to it, for example with OpenTelemetry:

```csharp
builder.Services.AddOpenTelemetry()
    .WithMetrics(metrics => metrics.AddMeter("Digihaven.Library.FeatureGate"))
    .WithTracing(tracing => tracing.AddSource("Digihaven.Library.FeatureGate"));
```

| Metric                              | Type      | Unit           | Tags                                                                                  |
|-------------------------------------|-----------|----------------|---------------------------------------------------------------------------------------|
| `featuregate.remote.refreshes`      | counter   | `{refresh}`    | `feature`, `source`, `outcome`: `success`, `no_value`, `failure`, `last_known_good`   |
| `featuregate.remote.fetch.duration` | histogram | `s`            | same as above                                                                         |
| `featuregate.evaluations`           | counter   | `{evaluation}` | `feature`, `type`, and `variant` (the returned value) for boolean and integer results |

- `featuregate.evaluations` costs nothing when nobody listens: the library checks for a listener before building the
  tags. String results have no `variant` tag, because their values are unbounded and can come from a remote source.
- Every remote fetch is an activity named `FeatureGate remote fetch`, with the tags `featuregate.feature`,
  `featuregate.source` and `featuregate.outcome`. A failed fetch has the `Error` status and an `exception` event.
- The meter is created through the host's `IMeterFactory`, so it follows the lifetime of the service provider.

## Testing code that uses the feature gate

The **`Digihaven.Library.FeatureGate.Testing`** package gives you an in-memory `IFeatureGate`, set up in code:

```
dotnet add package Digihaven.Library.FeatureGate.Testing
```

```csharp
var gate = new InMemoryFeatureGate()
    .WithBoolean("NewCheckout", true)
    .WithSelector("ApiVersion", 2)
    .WithString("Theme", "dark")
    .WithSticky("NewSearch", userId => userId == "alice")       // StickyPercentage: decide per key
    .WithStickySelector("Layout", tenantId => tenantId.Length % 3 + 1);

gate.WithBoolean("NewCheckout", false);   // later in the test: raises Changed
```

- It behaves like the real gate where tests rely on it: names are case-insensitive, an undeclared feature or the wrong
  read method throws `FeatureGateException`, a sticky feature read without a key throws, and every change raises
  `Changed`.
- In an integration test of your application (`WebApplicationFactory`...), replace the real gate:
  `services.AddInMemoryFeatureGate(gate => gate.WithBoolean("NewCheckout", true))`. It returns the gate, so the test can
  change features later.

`IFeatureGate` is an interface, so you can also mock it:

```csharp
var gate = Substitute.For<IFeatureGate>();   // NSubstitute, Moq...
gate.IsEnabled("NewCheckout").Returns(true);
```

To test with the real rules (types, validation, schedules), build a gate from an in-memory configuration. Without a
host, no remote source is called:

```csharp
var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
{
    ["FeatureGate:Features:NewCheckout:Type"] = "Boolean",
    ["FeatureGate:Features:NewCheckout:Value"] = "false",
}).Build();

var services = new ServiceCollection();
services.AddSingleton<TimeProvider>(new FakeTimeProvider(DateTimeOffset.Parse("2026-12-24T10:00:00Z")));   // optional: controls schedules
services.AddFeatureGate(configuration);

var gate = services.BuildServiceProvider().GetRequiredService<IFeatureGate>();
```

- Schedules read the time from the registered `TimeProvider` (`FakeTimeProvider` is in
  `Microsoft.Extensions.TimeProvider.Testing`).
- `Percentage` and `Ranged` features are random on every call. In tests, use `0` / `100`, or weights such as `[0, 100]`,
  to get a fixed result.

## Performance and thread safety

- `IFeatureGate` is a singleton, safe to call from any thread, as often as you need (on every request, in loops...).
- Reads are lock-free: the features live in an immutable snapshot, which is swapped atomically when appsettings is
  reloaded or a remote value arrives.
- Reading a feature costs a dictionary lookup plus the evaluation of its value: a few tens of nanoseconds, without
  allocating (a sticky read also hashes its key with SHA-256). Random rolls use `Random.Shared`, which is thread-safe.
  The [benchmarks](https://github.com/digihaven-lab/Digihaven.Library.FeatureGate/tree/HEAD/benchmarks/Digihaven.Library.FeatureGate.Benchmarks)
  measure every read method.
- Remote sources are called only by the background polling, never when you read a feature: a slow or failing source
  never slows down `IsEnabled` or `GetSelector`.

## Sample

A runnable ASP.NET Core sample is in [
`samples/Digihaven.Library.FeatureGate.Sample`](https://github.com/digihaven-lab/Digihaven.Library.FeatureGate/tree/HEAD/samples/Digihaven.Library.FeatureGate.Sample):
run `dotnet run --project samples/Digihaven.Library.FeatureGate.Sample`, then use `Sample.http`. It hosts its own fake
flag servers and SQLite databases, and shows:

| Feature                          | Shows                                                                                                                                |
|----------------------------------|--------------------------------------------------------------------------------------------------------------------------------------|
| `NewCheckout` ... `Banner`       | Every feature type from appsettings only, including two scheduled features side by side                                              |
| `Search`                         | `Database` source, global `ConnectionStringName`, default query, per-feature polling interval                                        |
| `Shipping`                       | `Database` source with its own `Database:Query` (another table)                                                                      |
| `Warehouse`                      | `Database` source with its own inline `Database:ConnectionString` (another database)                                                 |
| `Layout`                         | `Http` source, default client with an API-key handler (without it, the server answers 401 and the appsettings value applies)         |
| `Delivery`                       | `Http` source, named client `Partner`: two handlers in order, plus the `configure` callback (handler, `User-Agent`, primary handler) |
| `PaymentMode`                    | `Http` source, the application's own `Payments` client reused with `UseExistingHttpClient`                                           |
| `Recommendations`                | Custom provider calling an API with its own logic through `IHttpClientFactory`                                                       |
| `NewSearch`                      | `StickyPercentage`: `/search/engine` with an `X-User` header always answers the same for the same user                               |
| `OldCheckout`                    | `Owner`, `ExpiresOn` in the past and `ExpiredValue`: `/features/OldCheckout/details` shows `Expired`                                 |
| `/beta/checkout`, `/beta/search` | Endpoints gated with `.RequireFeature(...)`; the key of sticky features comes from `X-User`                                          |
| `/features/{name}/details`       | `GetDetails`; every change is logged through the `Changed` event                                                                     |

`GET /servers/{server}/last-request` shows the headers each client sent, including `X-Pipeline`, the order in which its
handlers ran. The health check is at `/health`.

## Versioning and changelog

- Versions follow [Semantic Versioning](https://semver.org): `MAJOR.MINOR.PATCH`, and `MAJOR.MINOR.PATCH-suffix` for
  pre-releases.
- Before `1.0.0`, breaking changes can happen in a minor version. They are always marked as breaking in the changelog.
- [`CHANGELOG.md`](https://github.com/digihaven-lab/Digihaven.Library.FeatureGate/blob/HEAD/CHANGELOG.md) is generated
  from the commit messages at each release, and is created by the first one. Every version is also listed
  in [GitHub Releases](https://github.com/digihaven-lab/Digihaven.Library.FeatureGate/releases), with its notes and its
  package.

## Documentation

| Document                                                                                                                        | Content                                                                                                            |
|---------------------------------------------------------------------------------------------------------------------------------|--------------------------------------------------------------------------------------------------------------------|
| [Rules and constraints](https://github.com/digihaven-lab/Digihaven.Library.FeatureGate/blob/HEAD/docs/rules-and-constraints.md) | Every rule the library enforces: names, values, schedules, settings, remote sources, and when each rule is checked |
| [Development](https://github.com/digihaven-lab/Digihaven.Library.FeatureGate/blob/HEAD/docs/development.md)                     | Architecture (one project per layer and adapter), packaging, build and test commands, CI/CD pipelines and releases |
| [Contributing](https://github.com/digihaven-lab/Digihaven.Library.FeatureGate/blob/HEAD/CONTRIBUTING.md)                        | How to contribute, conventions, and the contributor licence agreement                                              |
| [Security](https://github.com/digihaven-lab/Digihaven.Library.FeatureGate/blob/HEAD/SECURITY.md)                                | How to report a vulnerability privately                                                                            |

## Licence

Copyright (c) 2026 [digihaven-lab](https://github.com/digihaven-lab). Licensed under the
**[PolyForm Small Business License 1.0.0](https://github.com/digihaven-lab/Digihaven.Library.FeatureGate/blob/HEAD/LICENSE.md)**.

The source code is public, but this is **not an OSI-approved open-source licence**: use by larger organisations is
reserved.

| Who                                                                                                                                                                                                                                                  | Can use, modify and redistribute it for free?                                               |
|------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|---------------------------------------------------------------------------------------------|
| Individuals, for themselves: personal projects, learning, hobby                                                                                                                                                                                      | Yes                                                                                         |
| Any organisation (company, non-profit, school, public body...) with **fewer than 100 people** (employees and contractors) **and less than 1,000,000 USD** revenue (2019 dollars, inflation-adjusted) in the prior tax year, counting its whole group | Yes                                                                                         |
| Any other organisation, **including large non-profits, universities and public bodies**                                                                                                                                                              | **No**: ask for a commercial licence at [contact@digihaven.fr](mailto:contact@digihaven.fr) |
| An employee or contractor using it for a large organisation                                                                                                                                                                                          | **No**: the size of the organisation you work for counts, not your own                      |

- **Commercial licence**: write to [contact@digihaven.fr](mailto:contact@digihaven.fr) with the name of your
  organisation, its size, and how you use the library.
- **Modifications**: you may change the code and distribute your changes. There is no obligation to publish them.
- **Redistribution**: anyone you give a copy to must also receive the licence terms (or their URL) and the
  `Required Notice:` line
  of [LICENSE.md](https://github.com/digihaven-lab/Digihaven.Library.FeatureGate/blob/HEAD/LICENSE.md). The NuGet
  package already contains both.
- **Patents**: the licence includes a patent grant, which ends for anyone who claims the software infringes a patent.
- **Name**: the licence grants no right to the "Digihaven" name or logo.
- **No warranty**: the software comes as is.

This summary is for convenience.
Only [LICENSE.md](https://github.com/digihaven-lab/Digihaven.Library.FeatureGate/blob/HEAD/LICENSE.md) is legally
binding.
