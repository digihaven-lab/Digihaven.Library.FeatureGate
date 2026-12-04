using Digihaven.Library.FeatureGate.Adapters.Driven.Configuration;
using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;
using Microsoft.Extensions.Options;

namespace Digihaven.Library.FeatureGate.UnitTests.Adapters.Driven.Configuration;

public class OptionsFeatureCatalogSourceTests
{
    private static readonly FeatureCatalog First =
        TestFeatures.Catalog(TestFeatures.Local("A", new SelectorBehaviour(1)));

    private static readonly FeatureCatalog Second =
        TestFeatures.Catalog(TestFeatures.Local("A", new SelectorBehaviour(2)));

    private readonly RecordingDiagnostics _diagnostics = new();

    [Fact]
    public void Constructor_InvalidInitialOptions_ThrowsConfigurationError()
    {
        var error = new InvalidFeatureDefinitionException("bad");
        var monitor = new ManualOptionsMonitor(new FeatureGateOptions { Error = error });

        Should.Throw<InvalidFeatureDefinitionException>(() => new OptionsFeatureCatalogSource(monitor, _diagnostics))
            .ShouldBeSameAs(error);
    }

    [Fact]
    public void Constructor_NoCatalog_UsesEmpty()
    {
        using var source =
            new OptionsFeatureCatalogSource(new ManualOptionsMonitor(new FeatureGateOptions()), _diagnostics);

        source.Current.ShouldBeSameAs(FeatureCatalog.Empty);
    }

    [Fact]
    public void Reload_Valid_UpdatesCurrentAndNotifiesListeners()
    {
        var monitor = new ManualOptionsMonitor(new FeatureGateOptions { Catalog = First });
        using var source = new OptionsFeatureCatalogSource(monitor, _diagnostics);
        var received = new List<FeatureCatalog>();
        source.Subscribe(received.Add);

        monitor.Change(new FeatureGateOptions { Catalog = Second });

        source.Current.ShouldBeSameAs(Second);
        received.ShouldBe([Second]);
    }

    [Fact]
    public void Reload_WithoutCatalog_UsesEmpty()
    {
        var monitor = new ManualOptionsMonitor(new FeatureGateOptions { Catalog = First });
        using var source = new OptionsFeatureCatalogSource(monitor, _diagnostics);

        monitor.Change(new FeatureGateOptions());

        source.Current.ShouldBeSameAs(FeatureCatalog.Empty);
    }

    [Fact]
    public void Reload_Invalid_KeepsPreviousCatalogAndReports()
    {
        var monitor = new ManualOptionsMonitor(new FeatureGateOptions { Catalog = First });
        using var source = new OptionsFeatureCatalogSource(monitor, _diagnostics);
        var received = new List<FeatureCatalog>();
        source.Subscribe(received.Add);

        monitor.Change(new FeatureGateOptions { Error = new InvalidFeatureDefinitionException("bad") });

        source.Current.ShouldBeSameAs(First);
        received.ShouldBeEmpty();
        _diagnostics.RejectedReloads.ShouldHaveSingleItem().Message.ShouldBe("bad");
    }

    [Fact]
    public void Subscription_Disposed_StopsNotifications()
    {
        var monitor = new ManualOptionsMonitor(new FeatureGateOptions { Catalog = First });
        using var source = new OptionsFeatureCatalogSource(monitor, _diagnostics);
        var received = new List<FeatureCatalog>();
        var subscription = source.Subscribe(received.Add);

        subscription.Dispose();
        subscription.Dispose();
        monitor.Change(new FeatureGateOptions { Catalog = Second });

        received.ShouldBeEmpty();
    }

    [Fact]
    public void Dispose_UnregistersFromMonitor()
    {
        var monitor = new ManualOptionsMonitor(new FeatureGateOptions { Catalog = First });
        var source = new OptionsFeatureCatalogSource(monitor, _diagnostics);

        source.Dispose();
        monitor.Change(new FeatureGateOptions { Catalog = Second });

        source.Current.ShouldBeSameAs(First);
    }

    [Fact]
    public void NullArguments_Throw()
    {
        var monitor = new ManualOptionsMonitor(new FeatureGateOptions());

        Should.Throw<ArgumentNullException>(() => new OptionsFeatureCatalogSource(null!, _diagnostics));
        Should.Throw<ArgumentNullException>(() => new OptionsFeatureCatalogSource(monitor, null!));
        using var source = new OptionsFeatureCatalogSource(monitor, _diagnostics);
        Should.Throw<ArgumentNullException>(() => source.Subscribe(null!));
    }

    private sealed class ManualOptionsMonitor(FeatureGateOptions initial) : IOptionsMonitor<FeatureGateOptions>
    {
        private Action<FeatureGateOptions, string?>? _listener;

        public FeatureGateOptions CurrentValue { get; private set; } = initial;

        public FeatureGateOptions Get(string? name)
        {
            return CurrentValue;
        }

        public IDisposable OnChange(Action<FeatureGateOptions, string?> listener)
        {
            _listener = listener;
            return new Registration(() => _listener = null);
        }

        public void Change(FeatureGateOptions options)
        {
            CurrentValue = options;
            _listener?.Invoke(options, Options.DefaultName);
        }

        private sealed class Registration(Action onDispose) : IDisposable
        {
            public void Dispose()
            {
                onDispose();
            }
        }
    }
}
