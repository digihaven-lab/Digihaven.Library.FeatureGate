# Rules and constraints (reference)

Every rule the library enforces, in one place.

## When the rules are checked

| Moment                              | What happens when a rule is broken                                                                                                                                                                                                                                                                                      |
|-------------------------------------|-------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| **Startup**                         | Every rule is checked, and **all** errors are reported together in one `InvalidFeatureDefinitionException`. Each error is prefixed with the feature name. The host fails to start, because the polling service needs `IFeatureGate`. Without a host, the exception is thrown the first time `IFeatureGate` is resolved. |
| **Hot reload** (appsettings edited) | Same rules. If the new configuration is invalid, the error is logged and the **previous configuration stays active**.                                                                                                                                                                                                   |
| **Remote value received**           | Same rules as appsettings, for the feature's type. If the value is invalid, it is ignored, a warning is logged, and the **appsettings value** applies. Nothing is thrown.                                                                                                                                               |
| **Reading a feature**               | An undeclared name, or a method that doesn't match the type, throws `FeatureGateException`.                                                                                                                                                                                                                             |

## Feature names

- A name is the key under `FeatureGate:Features`. It must not be empty, and surrounding spaces are trimmed.
- Names are **case-insensitive**: `GetSelector("campaign")` reads `Campaign`. Two names that differ only by case are a
  duplicate, and the host fails to start.
- A name can't contain `:`, which .NET configuration uses as its separator.
- Only declared features exist. There is no implicit `false` for an unknown name: reading one throws.

## Properties of a feature

| Property              | Required                                     | Rule                                                                                                                                                                          |
|-----------------------|----------------------------------------------|-------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| `Type`                | yes                                          | One of `Boolean`, `Percentage`, `StickyPercentage`, `Ranged`, `StickyRanged`, `Selector`, `StringSelector`, `ScheduledSelector`, `ScheduledStringSelector`. Case-insensitive. |
| `Value`               | yes, except for scheduled types              | Shape depends on the type (see below).                                                                                                                                        |
| `Default`, `Schedule` | `Default` yes, `Schedule` no                 | Scheduled types only.                                                                                                                                                         |
| `Description`         | no                                           | Free text, returned by `GetDescription`.                                                                                                                                      |
| `Owner`               | no                                           | Free text: who owns the feature.                                                                                                                                              |
| `ExpiresOn`           | no                                           | A UTC date with a `Z` suffix (same formats as schedules). From that instant on, the feature returns `ExpiredValue`.                                                           |
| `ExpiredValue`        | with `ExpiresOn`, except for scheduled types | The value returned after expiry (see [Expiry](#expiry)). Not allowed without `ExpiresOn`.                                                                                     |
| `Remote`              | no                                           | `{ "Source": "...", "Key": "..." }`. Both are required when `Remote` is present.                                                                                              |
| `Settings`            | no                                           | Overrides the global settings for this feature. Ignored if the feature has no `Remote`.                                                                                       |

Unknown properties are **ignored, not reported**. A typo such as `"Valeu"` shows up as "`Value` is required". A typo
inside `Settings`, such as `"Intervall"`, is silently ignored, so the default applies.

## Values by type

| Type                      | `Value`           | Constraints                                                                                                                                                                                                                                           | Read with                |
|---------------------------|-------------------|-------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|--------------------------|
| `Boolean`                 | `true` / `false`  | Only `true` or `false`, in any case. `1`, `0` and `"yes"` are rejected.                                                                                                                                                                               | `IsEnabled`              |
| `Percentage`              | a number          | Between **0 and 100** inclusive. Decimals are allowed (`12.5`). `0` is always off and `100` always on. A new random roll is drawn on every call.                                                                                                      | `IsEnabled`              |
| `Ranged`                  | a list of numbers | At least one weight, none negative, and the total must be **exactly 100**. Decimals are allowed (`[33.3, 33.3, 33.4]`). A weight of `0` is never picked. Returns the **1-based** position of the picked weight, with a new random roll on every call. | `GetSelector`            |
| `StickyPercentage`        | a number          | Same constraints as `Percentage`. The answer depends on the key passed by the caller: the same key always gets the same answer. Reading it without a key throws.                                                                                      | `IsEnabled(name, key)`   |
| `StickyRanged`            | a list of numbers | Same constraints as `Ranged`. The bucket depends on the key passed by the caller. Reading it without a key throws.                                                                                                                                    | `GetSelector(name, key)` |
| `Selector`                | an integer        | A 32-bit integer. Decimals are rejected.                                                                                                                                                                                                              | `GetSelector`            |
| `StringSelector`          | a string          | Any string, including an empty one.                                                                                                                                                                                                                   | `GetStringSelector`      |
| `ScheduledSelector`       | (none)            | `Default` is a 32-bit integer, and so is every window's `Value`.                                                                                                                                                                                      | `GetSelector`            |
| `ScheduledStringSelector` | (none)            | `Default` and every window's `Value` are strings.                                                                                                                                                                                                     | `GetStringSelector`      |

Numbers always use a `.` as the decimal separator, whatever the server's culture.

## Schedules

- `Default` is **mandatory**. `Schedule` may be empty or missing, in which case `Default` always applies.
- Every window needs `From` and `Value`. `To` is optional **only on the last window**, which then applies from `From`
  onwards.
- Dates must be **UTC with a `Z`**, in one of these formats:
    - `2026-12-01T00:00Z`
    - `2026-12-01T00:00:00Z`
    - `2026-12-01T00:00:00.123Z`

  Date-only values (`2026-12-01`), local times (`2026-12-01T00:00:00`) and offsets (`+01:00`) are rejected.
- `From` is **inclusive** and `To` is **exclusive**. `From` must be strictly before `To`.
- Windows **must not overlap**. Touching windows (`To` = next `From`) are fine. Their order in the file doesn't matter:
  they are sorted by `From`.
- `Default` applies before the first window, in gaps, and after a last window that has a `To`.
- One `Schedule` per feature. To run two schedules, declare two features.

## Sticky types

- The key is any string (a user id, a tenant, a device...). It is case-sensitive; the feature name is not.
- The answer is computed from SHA-256 of `lowercase(name) + ":" + key`: it is stable across instances, restarts and
  library versions.
- A sticky feature read without a key throws `FeatureGateException`. The key overloads accept every type; the non-sticky
  types ignore the key.

## Expiry

- `ExpiresOn` is the **first expired instant**: at `ExpiresOn` and after, the feature returns `ExpiredValue`.
- `ExpiredValue` has the shape of the value returned by the read method, not of `Value`:

  | Type                                        | `ExpiredValue`                                                         |
  |---------------------------------------------|------------------------------------------------------------------------|
  | `Boolean`, `Percentage`, `StickyPercentage` | `true` / `false`                                                       |
  | `Ranged`, `StickyRanged`                    | an integer between **1 and the number of weights**                     |
  | `Selector`, `ScheduledSelector`             | a 32-bit integer (optional for `ScheduledSelector`: `Default` applies) |
  | `StringSelector`, `ScheduledStringSelector` | a string (optional for `ScheduledStringSelector`: `Default` applies)   |

- After expiry, the appsettings value **and the remote value** are ignored. A remote source can't change `Owner`,
  `ExpiresOn` or `ExpiredValue`.
- The expiry is logged once per feature and date, as a warning (EventId `1005`). A hot reload that changes `ExpiresOn`
  is logged again when the new date passes.

## Settings

| Setting                         | Format                                    | Constraint                                                                                   | Default                                                       |
|---------------------------------|-------------------------------------------|----------------------------------------------------------------------------------------------|---------------------------------------------------------------|
| `Polling:Enabled`               | `true` / `false`                          |                                                                                              | `false`                                                       |
| `Polling:Interval`              | duration `hh:mm:ss[.fff]` or `d.hh:mm:ss` | greater than zero                                                                            | `00:01:00`                                                    |
| `Polling:Timeout`               | duration                                  | greater than zero                                                                            | `00:00:10`                                                    |
| `Polling:Jitter`                | number (percent)                          | between 0 and 50                                                                             | `10`                                                          |
| `Polling:MaxBackoff`            | duration                                  | greater than zero                                                                            | `00:05:00`                                                    |
| `HealthCheck:Enabled`           | `true` / `false`                          |                                                                                              | `false`                                                       |
| `HealthCheck:MaxStaleness`      | duration                                  | greater than zero                                                                            | `00:05:00`                                                    |
| `Http:BaseUrl`                  | URL                                       | absolute `http` or `https`                                                                   | none                                                          |
| `Http:Client`                   | name                                      | not empty; declared in code with `AddHttpClient(name, ...)` or `UseExistingHttpClient(name)` | the default HTTP client                                       |
| `Database:ConnectionStringName` | name                                      | not empty; must exist under `ConnectionStrings`                                              | none                                                          |
| `Database:ConnectionString`     | connection string                         | not empty                                                                                    | none                                                          |
| `Fallback:LastKnownGoodMaxAge`  | duration                                  | greater than zero                                                                            | none (a failure drops the remote value at once)               |
| `Database:Query`                | SQL                                       | not empty; must use the `Key` parameter (`@Key` for most databases)                          | `SELECT Value FROM FeatureGateValues WHERE FeatureKey = @Key` |

- **Priority**: each setting resolves independently, from the feature's `Settings`, then the global
  `FeatureGate:Settings`, then the default. Values replace each other and never add up.
- **One exception**: `Database:ConnectionString` and `Database:ConnectionStringName` form **one** setting, the
  connection. Setting either one replaces the whole connection from the level below. Setting both at the **same level**
  is an error.
- **Not checked, but advised**:
    - Keep `Polling:Timeout` shorter than `Polling:Interval`.
    - Keep `HealthCheck:MaxStaleness` longer than `Polling:Interval`. Otherwise the health check reports Degraded
      between two normal polls.

## Remote sources

- `Remote:Source` must name a registered provider, case-insensitive.
    - `Http` is always registered.
    - `Database` is registered by `AddDatabaseProvider(...)`. **Only one database factory** is allowed.
    - Custom names come from `AddRemoteProvider<T>()`.
    - Two providers with the same name are an error, so don't name a custom provider `Http` or `Database`.
- `Remote:Key` is the identifier of the value **in the remote source**, separate from the feature name.
    - It is required and free text.
    - `Http` adds it to the URL, escaped: `GET {BaseUrl}/{Key}`.
    - `Database` binds it to the `Key` parameter, never pasted into the SQL.
    - Several features may share a key.
- `Source: Http` requires an effective `Http:BaseUrl`, set on the feature or globally.
- **HTTP clients** (see [HTTP clients and message handlers](../README.md#http-clients-and-message-handlers)):
    - The client of an `Http` feature is its effective `Http:Client`: the feature's, then the global one, then the
      default client.
    - A named client must be declared in code with `AddHttpClient(name, ...)` or `UseExistingHttpClient(name)`,
      otherwise the host fails to start. Names are case-insensitive.
    - Each client is declared **once**, with all its handlers in that single call. A second declaration throws
      `InvalidOperationException`.
    - A name is either declared by the feature gate (`AddHttpClient`) or reused from the application
      (`UseExistingHttpClient`), never both.
    - Named clients don't inherit the default client's handlers. A reused client is used as is.
- `Source: Database` requires an effective connection, set on the feature or globally. A `ConnectionStringName` is
  checked at startup and looked up again on every fetch.
- The **type is always the one in appsettings**. A remote source can change the value, never the type.
- **Payloads** (the HTTP body, or the database cell) are JSON matching the type:
    - `Boolean`: `true`
    - `Percentage`, `StickyPercentage` / `Selector`: `25`
    - `Ranged`, `StickyRanged`: `[10, 60, 30]`
    - `StringSelector`: `"dark"`
    - scheduled types: `{ "Default": ..., "Schedule": [ ... ] }`, with property names in any case.
    - A scalar written as a JSON string is accepted too (`"2"` for a `Selector`).
- **"No value"**: the appsettings value applies and it counts as a successful refresh. This covers an HTTP `404`, and a
  database with no row or a `NULL` cell.
- **Failure**: the appsettings value applies (or the last good remote value, see below), a warning is logged, and the
  health check may report Degraded. This covers:
    - any other non-success HTTP status;
    - an exception;
    - a timeout (`Polling:Timeout`);
    - invalid JSON, including an empty body;
    - a JSON `null` body;
    - a value that breaks a rule above.
- **Last known good**: with an effective `Fallback:LastKnownGoodMaxAge`, a failure keeps the current remote value if it
  was received less than that duration ago (logged with EventId `1003`). Once older, and while the source keeps failing,
  it is dropped and the appsettings value applies (checked about every second). A success, including "no value", always
  replaces it.
- **Fetching**:
    - Every remote feature is fetched **once at startup**, even with polling disabled.
    - After that, a feature is refetched only if its effective `Polling:Enabled` is `true`, on its own interval.
    - Each wait is `Interval` shortened by a random part of `Polling:Jitter` percent: it is never longer than
      `Interval`.
    - After *n* consecutive failures the wait is `Interval x 2^n`, capped by `Polling:MaxBackoff` (and never below
      `Interval`). A success restores `Interval`.
    - Polling needs a host (ASP.NET Core or the generic host).

## Health check

- It is registered only if at least one **remote** feature has an effective `HealthCheck:Enabled` of `true`, and it
  checks only those features.
- It reports **Degraded**, never Unhealthy, when one of them hasn't refreshed successfully within its `MaxStaleness`.

## Configuration sources

- .NET merges sources (`appsettings.json`, `appsettings.{Environment}.json`, environment variables...) key by key, and
  arrays index by index. See [Overriding a feature per environment](../README.md#overriding-a-feature-per-environment).
- Hot reload watches the `FeatureGate` section. A change to `ConnectionStrings` is picked up on the next fetch, without
  a reload.
