using System.Text.Json.Serialization;
using Digihaven.Library.FeatureGate.Application.Ports.Driving;
using Digihaven.Library.FeatureGate.AspNetCore;
using Digihaven.Library.FeatureGate.DependencyInjection;
using Digihaven.Library.FeatureGate.Sample;
using Microsoft.Data.Sqlite;

var builder = WebApplication.CreateBuilder(args);

// --- 1. Clients of the application itself (not the feature gate) -----------------------------------------------------
// "Payments": an existing client of the application, reused as is by the feature gate (UseExistingHttpClient below).
builder.Services.AddTransient<PaymentsKeyHandler>();
builder.Services.AddHttpClient("Payments").AddHttpMessageHandler<PaymentsKeyHandler>();

// "PartnerApi": used by the custom PartnerApiProvider (an API the built-in Http source can't call).
builder.Services.AddTransient<PartnerAuthHandler>();
builder.Services.AddHttpClient(PartnerApiProvider.ClientName,
        client => client.BaseAddress = new Uri(builder.Configuration["Sample:PartnerApiUrl"]!))
    .AddHttpMessageHandler<PartnerAuthHandler>();

// --- 2. The feature gate -----------------------------------------------------------------------------------------------
// Every feature comes from the "FeatureGate" section of appsettings.json.
// Each HTTP client of the feature gate is declared once, with ALL its handlers, in pipeline order (the first is the outermost).
builder.Services.AddFeatureGate(builder.Configuration)
    // Database source: the ADO.NET factory of the database.
    .AddDatabaseProvider(SqliteFactory.Instance)
    // Default HTTP client: used by every Http feature that doesn't choose another one ("Layout").
    .AddHttpClient(handlers => handlers.Add<ApiKeyHandler>())
    // Named HTTP client "Partner", chosen with "Http": { "Client": "Partner" } ("Delivery").
    .AddHttpClient(
        "Partner",
        handlers => handlers
            .Add<PartnerAuthHandler>() // 1st, outermost
            .Add<TracingHandler>(), // 2nd
        client => client // anything else, through the IHttpClientBuilder; runs inside the listed handlers
            .AddHttpMessageHandler(() => new ConfiguredHandler())
            .ConfigureHttpClient(http => http.DefaultRequestHeaders.UserAgent.ParseAdd("feature-gate-partner/1.0"))
            .ConfigurePrimaryHttpMessageHandler(() =>
                new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) }))
    // The application's own "Payments" client, reused as is ("PaymentMode").
    .UseExistingHttpClient("Payments")
    // A custom remote source ("Recommendations").
    .AddRemoteProvider<PartnerApiProvider>();

// ASP.NET Core integration (Digihaven.Library.FeatureGate.AspNetCore): the key of sticky features comes from the X-User header.
builder.Services.AddFeatureGateAspNetCore(options =>
    options.KeyResolver = context => context.Request.Headers["X-User"].FirstOrDefault());

builder.Services.AddHealthChecks();

// Enums as names in JSON responses (FeatureDetails.Type and ValueSource: "Boolean", "Remote"... rather than numbers).
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

// --- 3. Fake remote sources --------------------------------------------------------------------------------------------
// The databases read by the Database features, and four fake flag servers hosted in this app.
// The very first fetch may run before Kestrel listens: it then logs a warning and serves appsettings until the next poll.
var database = new SampleDatabase(
    app.Configuration.GetConnectionString("FeatureGate")!,
    app.Configuration["FeatureGate:Features:Warehouse:Settings:Database:ConnectionString"]!);
database.Seed();

app.MapFakeFlagServers();

app.MapPut("/db/{table}/{key}", async (string table, string key, HttpRequest request) =>
{
    using var reader = new StreamReader(request.Body);
    return database.Set(table, key, await reader.ReadToEndAsync()) ? Results.NoContent() : Results.NotFound();
});

app.MapDelete("/db/{table}/{key}", (string table, string key) =>
    database.Delete(table, key) ? Results.NoContent() : Results.NotFound());

// Log every change: hot reload, remote values applied or dropped, expires.
app.Services.GetRequiredService<IFeatureGate>().Changed += (_, args) =>
    app.Logger.LogInformation("Features changed: {Features}", string.Join(", ", args.Features));

// --- 4. Reading features -----------------------------------------------------------------------------------------------
app.MapGet("/features", (IFeatureGate gate) => new
{
    // appsettings only
    NewCheckout = gate.IsEnabled("NewCheckout"),
    BetaUi = gate.IsEnabled("BetaUi"), // new random roll on every call
    Pricing = gate.GetSelector("Pricing"), // 1, 2 or 3, new random roll on every call
    ApiVersion = gate.GetSelector("ApiVersion"),
    Theme = gate.GetStringSelector("Theme"),
    Campaign = gate.GetSelector("Campaign"), // two scheduled features, each with its own schedule
    Promo = gate.GetSelector("Promo"),
    Banner = gate.GetStringSelector("Banner"),

    // Database source
    Search = gate.GetSelector("Search"), // global connection, default query
    Shipping = gate.GetSelector("Shipping"), // its own query (ShippingFlags table)
    Warehouse = gate.GetStringSelector("Warehouse"), // its own inline connection string (warehouse.db)

    // Http source
    Layout = gate.GetStringSelector("Layout"), // default client (ApiKeyHandler)
    Delivery = gate.GetStringSelector("Delivery"), // "Partner" client (PartnerAuthHandler, TracingHandler, configure)
    PaymentMode = gate.GetStringSelector("PaymentMode"), // the application's "Payments" client, reused as is

    // Custom source
    Recommendations = gate.GetStringSelector("Recommendations") // PartnerApiProvider through IHttpClientFactory
});

app.MapGet("/features/{name}/description", (string name, IFeatureGate gate) =>
    gate.Features.Contains(name, StringComparer.OrdinalIgnoreCase)
        ? Results.Ok(gate.GetDescription(name))
        : Results.NotFound());

// Why a feature returns what it returns: value source (appsettings, remote, last known good, expired), refreshes, owner...
app.MapGet("/features/{name}/details", (string name, IFeatureGate gate) =>
    gate.Features.Contains(name, StringComparer.OrdinalIgnoreCase)
        ? Results.Ok(gate.GetDetails(name))
        : Results.NotFound());

// Sticky rollout: the same user always gets the same answer (20% of users).
app.MapGet("/search/engine", (HttpRequest request, IFeatureGate gate) =>
{
    if (request.Headers["X-User"].FirstOrDefault() is { } user)
    {
        return gate.IsEnabled("NewSearch", user) ? "new search engine" : "classic search engine";
    }

    return "send an X-User header";
});

// Gated endpoints: 404 when the feature is disabled (Digihaven.Library.FeatureGate.AspNetCore).
app.MapGet("/beta/checkout", () => "the new checkout endpoint").RequireFeature("NewCheckout");
app.MapGet("/beta/search", () => "the new search endpoint, for 20% of users").RequireFeature("NewSearch");

// The typical use: switch between the state of the code before and after a change.
app.MapGet("/checkout", (IFeatureGate gate) =>
    gate.IsEnabled("NewCheckout") ? "new checkout flow" : "legacy checkout flow");

app.MapHealthChecks("/health");

await app.RunAsync();
