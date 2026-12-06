# Digihaven.Library.FeatureGate.AspNetCore

[![NuGet](https://img.shields.io/nuget/v/Digihaven.Library.FeatureGate.AspNetCore)](https://www.nuget.org/packages/Digihaven.Library.FeatureGate.AspNetCore)
[![Licence: PolyForm Small Business 1.0.0](https://img.shields.io/badge/licence-PolyForm%20Small%20Business%201.0.0-blue)](https://github.com/digihaven-lab/Digihaven.Library.FeatureGate/blob/HEAD/LICENSE.md)
![.NET 9 | 10](https://img.shields.io/badge/.NET-9.0%20%7C%2010.0-512BD4)

ASP.NET Core integration for
[Digihaven.Library.FeatureGate](https://www.nuget.org/packages/Digihaven.Library.FeatureGate): an endpoint runs only
when its features are enabled. Otherwise the request gets a `404`, as if the endpoint didn't exist.

- `[FeatureGate("Name")]` on controllers and actions.
- `.RequireFeature("Name")` on minimal API endpoints and route groups.

The features themselves are declared in `appsettings.json` and registered with `AddFeatureGate`: see
the [main documentation](https://github.com/digihaven-lab/Digihaven.Library.FeatureGate/blob/HEAD/README.md).

## Installation

**Requirements**: .NET 9 or .NET 10, and an ASP.NET Core application.

```
dotnet add package Digihaven.Library.FeatureGate.AspNetCore
```

This package depends on `Digihaven.Library.FeatureGate` at exactly the same version, which is installed automatically.

## Gating endpoints

```csharp
using Digihaven.Library.FeatureGate.AspNetCore;            // RequireFeature, [FeatureGate], AddFeatureGateAspNetCore
using Digihaven.Library.FeatureGate.DependencyInjection;   // AddFeatureGate

builder.Services.AddFeatureGate(builder.Configuration);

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

## Options and sticky features

For **sticky** features, tell the package where the key of a request comes from. Without a key, a sticky feature counts
as disabled (logged at `Debug`, EventId `1101`):

```csharp
builder.Services.AddFeatureGateAspNetCore(options =>
{
    options.KeyResolver = context => context.User.FindFirstValue(ClaimTypes.NameIdentifier);
    options.DisabledStatusCode = StatusCodes.Status404NotFound;   // the default
});
```

`AddFeatureGateAspNetCore` is optional: without it, there is no key and a disabled feature answers `404`.

## More

| Document                                                                                                                        | Content                                                                         |
|---------------------------------------------------------------------------------------------------------------------------------|---------------------------------------------------------------------------------|
| [Main documentation](https://github.com/digihaven-lab/Digihaven.Library.FeatureGate/blob/HEAD/README.md)                        | Declaring features, feature types, remote overrides, logging (EventIds), health |
| [Rules and constraints](https://github.com/digihaven-lab/Digihaven.Library.FeatureGate/blob/HEAD/docs/rules-and-constraints.md) | Every rule the library enforces, and when each rule is checked                  |
| [Changelog](https://github.com/digihaven-lab/Digihaven.Library.FeatureGate/blob/HEAD/CHANGELOG.md)                              | Changes of every version (the three packages share the same version)            |
| [Issues](https://github.com/digihaven-lab/Digihaven.Library.FeatureGate/issues)                                                 | Questions and bug reports                                                       |

## Licence

Copyright (c) 2026 [digihaven-lab](https://github.com/digihaven-lab). Licensed under the
**[PolyForm Small Business License 1.0.0](https://github.com/digihaven-lab/Digihaven.Library.FeatureGate/blob/HEAD/LICENSE.md)**.

The source code is public, but this is **not an OSI-approved open-source licence**: it is free for individuals and for
organisations with fewer than 100 people and less than 1,000,000 USD revenue. Other organisations need a commercial
licence: write to [contact@digihaven.fr](mailto:contact@digihaven.fr). See
the [licence summary](https://github.com/digihaven-lab/Digihaven.Library.FeatureGate/blob/HEAD/README.md#licence);
only [LICENSE.md](https://github.com/digihaven-lab/Digihaven.Library.FeatureGate/blob/HEAD/LICENSE.md) is legally
binding.
