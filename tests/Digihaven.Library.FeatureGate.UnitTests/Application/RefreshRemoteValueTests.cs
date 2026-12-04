using Digihaven.Library.FeatureGate.Application;
using Digihaven.Library.FeatureGate.Application.Ports.Driven;
using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.Domain.Remote;
using Digihaven.Library.FeatureGate.Domain.Settings;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Digihaven.Library.FeatureGate.UnitTests.Application;

public sealed class RefreshRemoteValueTests : IDisposable
{
    private static readonly FeatureName SearchName = new("Search");
    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly IRemoteValueParser _parser = Substitute.For<IRemoteValueParser>();

    private readonly Feature _search = TestFeatures.Remote("Search", new SelectorBehaviour(1), "Stub", "search-version",
        timeout: TimeSpan.FromSeconds(2), baseUrl: new Uri("https://config.local"));

    private readonly FeatureSnapshotStore _store;

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 4, 0, 0, 0, TimeSpan.Zero));
    private readonly RemoteFreshnessTracker _tracker;

    public RefreshRemoteValueTests()
    {
        _tracker = new RemoteFreshnessTracker(_time);
        _store = new FeatureSnapshotStore(new StubCatalogSource(TestFeatures.Catalog(_search)));
        _parser.Parse(Arg.Any<Feature>(), "2").Returns(new SelectorBehaviour(2));
    }

    public void Dispose()
    {
        _store.Dispose();
    }

    private RefreshRemoteValue Create(params IFeatureValueProvider[] providers)
    {
        return new RefreshRemoteValue(providers, _parser, _store, _tracker, _diagnostics, _time);
    }

    private int CurrentValue()
    {
        _store.Current.TryGet(SearchName, out var feature);
        return ((SelectorBehaviour)feature!.Behaviour).Value;
    }

    [Fact]
    public async Task ExecuteAsync_Success_AppliesValueAndRecordsFreshness()
    {
        var provider = new StubValueProvider("stub", "2");

        var result = await Create(provider).ExecuteAsync(_search, CancellationToken.None);

        result.ShouldBeTrue();
        CurrentValue().ShouldBe(2);
        _tracker.GetLastSuccess(SearchName).ShouldNotBeNull();
        _diagnostics.Successes.ShouldHaveSingleItem().HasValue.ShouldBeTrue();

        var request = provider.Requests.ShouldHaveSingleItem();
        request.FeatureName.ShouldBe("Search");
        request.Key.ShouldBe("search-version");
        request.Type.ShouldBe(FeatureType.Selector);
        request.HttpBaseUrl.ShouldBe(new Uri("https://config.local"));
    }

    [Fact]
    public async Task ExecuteAsync_NoRemoteValue_RestoresAppsettingsAndCountsAsSuccess()
    {
        _store.ApplyRemote(SearchName, new SelectorBehaviour(5), DateTimeOffset.UnixEpoch);

        var result = await Create(new StubValueProvider("Stub", (string?)null))
            .ExecuteAsync(_search, CancellationToken.None);

        result.ShouldBeTrue();
        CurrentValue().ShouldBe(1);
        _tracker.GetLastSuccess(SearchName).ShouldNotBeNull();
        _diagnostics.Successes.ShouldHaveSingleItem().HasValue.ShouldBeFalse();
    }

    [Fact]
    public async Task ExecuteAsync_ProviderThrows_FallsBackToAppsettings()
    {
        _store.ApplyRemote(SearchName, new SelectorBehaviour(5), DateTimeOffset.UnixEpoch);
        var provider = Substitute.For<IFeatureValueProvider>();
        provider.Name.Returns("Stub");
        provider.FetchAsync(Arg.Any<RemoteValueRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("500"));

        var result = await Create(provider).ExecuteAsync(_search, CancellationToken.None);

        result.ShouldBeFalse();
        CurrentValue().ShouldBe(1);
        _tracker.GetLastSuccess(SearchName).ShouldBeNull();
        _tracker.GetLastFailure(SearchName)!.Message.ShouldBe("500");
        _diagnostics.Failures.ShouldHaveSingleItem().Exception.ShouldBeOfType<HttpRequestException>();
    }

    [Fact]
    public async Task ExecuteAsync_InvalidPayload_FallsBackToAppsettings()
    {
        _parser.Parse(Arg.Any<Feature>(), "oops").Throws(new InvalidFeatureDefinitionException("bad"));

        var result = await Create(new StubValueProvider("Stub", "oops")).ExecuteAsync(_search, CancellationToken.None);

        result.ShouldBeFalse();
        CurrentValue().ShouldBe(1);
        _diagnostics.Failures.ShouldHaveSingleItem().Exception.ShouldBeOfType<InvalidFeatureDefinitionException>();
    }

    [Fact]
    public async Task ExecuteAsync_Timeout_FallsBackWithTimeoutException()
    {
        var provider = new StubValueProvider("Stub", async (_, token) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return "2";
        });

        var running = Create(provider).ExecuteAsync(_search, CancellationToken.None);
        _time.Advance(TimeSpan.FromSeconds(2));
        var result = await running;

        result.ShouldBeFalse();
        CurrentValue().ShouldBe(1);
        var failure = _diagnostics.Failures.ShouldHaveSingleItem();
        failure.Exception.ShouldBeOfType<TimeoutException>().Message.ShouldContain("not received within");
    }

    [Fact]
    public async Task ExecuteAsync_CallerCancels_Throws()
    {
        using var cts = new CancellationTokenSource();
        var provider = new StubValueProvider("Stub", async (_, token) =>
        {
            await cts.CancelAsync();
            token.ThrowIfCancellationRequested();
            return "2";
        });

        await Should.ThrowAsync<OperationCanceledException>(() => Create(provider).ExecuteAsync(_search, cts.Token));
        _diagnostics.Failures.ShouldBeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_UnknownProvider_Fails()
    {
        var result = await Create(new StubValueProvider("Other", "2")).ExecuteAsync(_search, CancellationToken.None);

        result.ShouldBeFalse();
        _diagnostics.Failures.ShouldHaveSingleItem().Exception.Message
            .ShouldContain("No remote provider is registered with the name 'Stub'");
    }

    [Fact]
    public async Task ExecuteAsync_LocalFeature_DoesNothing()
    {
        var provider = new StubValueProvider("Stub", "2");

        var result = await Create(provider)
            .ExecuteAsync(TestFeatures.Local("Local", new SelectorBehaviour(1)), CancellationToken.None);

        result.ShouldBeFalse();
        provider.Requests.ShouldBeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_NullFeature_Throws()
    {
        await Should.ThrowAsync<ArgumentNullException>(() => Create().ExecuteAsync(null!, CancellationToken.None));
    }

    [Fact]
    public void Constructor_DuplicateProviderNames_Throws()
    {
        Should.Throw<FeatureGateException>(() =>
                Create(new StubValueProvider("Stub", "1"), new StubValueProvider("STUB", "2")))
            .Message.ShouldContain("Several remote providers");
        Should.Throw<ArgumentNullException>(() =>
            new RefreshRemoteValue(null!, _parser, _store, _tracker, _diagnostics, _time));
    }

    [Fact]
    public async Task ExecuteAsync_DatabaseSettings_AreSentToTheProvider()
    {
        var feature = TestFeatures.Remote("Search", new SelectorBehaviour(1), "Stub", "search-version",
            database: new DatabaseSettings(null, "FeatureGate", "SELECT 1 WHERE @Key IS NOT NULL"));
        var provider = new StubValueProvider("Stub", "2");

        await Create(provider).ExecuteAsync(feature, CancellationToken.None);

        var database = provider.Requests.ShouldHaveSingleItem().Database.ShouldNotBeNull();
        database.ConnectionString.ShouldBeNull();
        database.ConnectionStringName.ShouldBe("FeatureGate");
        database.Query.ShouldBe("SELECT 1 WHERE @Key IS NOT NULL");
    }

    [Fact]
    public async Task ExecuteAsync_HttpClientName_IsSentToTheProvider()
    {
        var settings = FeatureSettings.Default.Apply(new SettingsOverride(null, null,
            new HttpOverride(new Uri("https://config.local"), "Partner")));
        var feature = new Feature(SearchName, FeatureType.Selector, new SelectorBehaviour(1), null,
            new RemoteBinding("Stub", "search"), settings);
        var provider = new StubValueProvider("Stub", "2");

        await Create(provider).ExecuteAsync(feature, CancellationToken.None);

        provider.Requests.ShouldHaveSingleItem().HttpClientName.ShouldBe("Partner");
    }

    private static StubValueProvider Failing()
    {
        return new StubValueProvider("Stub", (_, _) => Task.FromException<string?>(new HttpRequestException("500")));
    }

    private RefreshRemoteValue CreateWithMaxAge(TimeSpan maxAge, out Feature feature,
        params IFeatureValueProvider[] providers)
    {
        feature = TestFeatures.Remote("Search", new SelectorBehaviour(1), "Stub", lastKnownGoodMaxAge: maxAge);
        _store.ReplaceCatalog(TestFeatures.Catalog(feature));
        return new RefreshRemoteValue(providers, _parser, _store, _tracker, _diagnostics, _time);
    }

    [Fact]
    public async Task ExecuteAsync_FailureWithinMaxAge_KeepsTheLastGoodValue()
    {
        var refresh = CreateWithMaxAge(TimeSpan.FromMinutes(10), out var feature, new StubValueProvider("Stub", "2"));
        await refresh.ExecuteAsync(feature, TestContext.Current.CancellationToken);
        var receivedAt = _time.GetUtcNow();
        _time.Advance(TimeSpan.FromMinutes(9));

        var failing = CreateWithMaxAge(TimeSpan.FromMinutes(10), out feature, Failing());
        (await failing.ExecuteAsync(feature, TestContext.Current.CancellationToken)).ShouldBeFalse();

        CurrentValue().ShouldBe(2);
        _diagnostics.Failures.ShouldHaveSingleItem().LastKnownGoodFetchedAt.ShouldBe(receivedAt);
    }

    [Fact]
    public async Task ExecuteAsync_FailureAfterMaxAge_RestoresAppsettings()
    {
        var refresh = CreateWithMaxAge(TimeSpan.FromMinutes(10), out var feature, new StubValueProvider("Stub", "2"));
        await refresh.ExecuteAsync(feature, TestContext.Current.CancellationToken);
        _time.Advance(TimeSpan.FromMinutes(11));

        var failing = CreateWithMaxAge(TimeSpan.FromMinutes(10), out feature, Failing());
        await failing.ExecuteAsync(feature, TestContext.Current.CancellationToken);

        CurrentValue().ShouldBe(1);
        _diagnostics.Failures.ShouldHaveSingleItem().LastKnownGoodFetchedAt.ShouldBeNull();
    }

    [Fact]
    public async Task ExecuteAsync_FailureWithoutMaxAge_RestoresAppsettings()
    {
        await Create(new StubValueProvider("Stub", "2")).ExecuteAsync(_search, TestContext.Current.CancellationToken);

        await Create(Failing()).ExecuteAsync(_search, TestContext.Current.CancellationToken);

        CurrentValue().ShouldBe(1);
        _diagnostics.Failures.ShouldHaveSingleItem().LastKnownGoodFetchedAt.ShouldBeNull();
    }
}
