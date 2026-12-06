# Digihaven.Library.FeatureGate.Testing

[![NuGet](https://img.shields.io/nuget/v/Digihaven.Library.FeatureGate.Testing)](https://www.nuget.org/packages/Digihaven.Library.FeatureGate.Testing)
[![Licence: PolyForm Small Business 1.0.0](https://img.shields.io/badge/licence-PolyForm%20Small%20Business%201.0.0-blue)](https://github.com/digihaven-lab/Digihaven.Library.FeatureGate/blob/HEAD/LICENSE.md)
![.NET 9 | 10](https://img.shields.io/badge/.NET-9.0%20%7C%2010.0-512BD4)

Test double for [Digihaven.Library.FeatureGate](https://www.nuget.org/packages/Digihaven.Library.FeatureGate): an
in-memory `IFeatureGate`, set up in code, with the same errors as the real gate and a `Changed` event. Use it in the
tests of an application that reads feature gates.

## Installation

**Requirements**: .NET 9 or .NET 10. Add it to your **test** projects only.

```
dotnet add package Digihaven.Library.FeatureGate.Testing
```

This package depends on `Digihaven.Library.FeatureGate` at exactly the same version, which is installed automatically.

## Setting up features in code

```csharp
using Digihaven.Library.FeatureGate.Testing;   // InMemoryFeatureGate, AddInMemoryFeatureGate

var gate = new InMemoryFeatureGate()
    .WithBoolean("NewCheckout", true)
    .WithSelector("ApiVersion", 2)
    .WithString("Theme", "dark")
    .WithSticky("NewSearch", userId => userId == "alice")       // StickyPercentage: decide per key
    .WithStickySelector("Layout", tenantId => tenantId.Length % 3 + 1);

gate.WithBoolean("NewCheckout", false);   // later in the test: raises Changed
```

It behaves like the real gate where tests rely on it: names are case-insensitive, an undeclared feature or the wrong
read method throws `FeatureGateException`, a sticky feature read without a key throws, and every change raises
`Changed`.

## Replacing the real gate in an integration test

In an integration test of your application (`WebApplicationFactory`...), replace the real gate:

```csharp
var gate = services.AddInMemoryFeatureGate(features => features.WithBoolean("NewCheckout", true));
```

`AddInMemoryFeatureGate` returns the gate, so the test can change features later.

## Other ways to test

You don't always need this package: `IFeatureGate` is an interface you can mock, and the real gate can be built from an
in-memory configuration to test with the real rules (types, validation, schedules). Both are described in
[Testing code that uses the feature gate](https://github.com/digihaven-lab/Digihaven.Library.FeatureGate/blob/HEAD/README.md#testing-code-that-uses-the-feature-gate).

## More

| Document                                                                                                                        | Content                                                                         |
|---------------------------------------------------------------------------------------------------------------------------------|---------------------------------------------------------------------------------|
| [Main documentation](https://github.com/digihaven-lab/Digihaven.Library.FeatureGate/blob/HEAD/README.md)                        | Declaring features, feature types, remote overrides, logging, metrics, health   |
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
