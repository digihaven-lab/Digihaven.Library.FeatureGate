using System.Collections.Concurrent;
using System.Diagnostics;
using Digihaven.Library.FeatureGate.Adapters.Driven.Diagnostics;
using Digihaven.Library.FeatureGate.Domain.Features;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Digihaven.Library.FeatureGate.UnitTests.Adapters.Driven.Diagnostics;

public sealed class LoggingFeatureGateDiagnosticsTests : IDisposable
{
    private static readonly FeatureName Search = new("Search");

    // Each test gets its own meter, so parallel tests never see each other's measurements.
    private readonly FeatureGateInstruments _instruments = new();
    private readonly RecordingLogger _logger = new();
    private readonly FakeTimeProvider _time = new();

    public void Dispose()
    {
        _instruments.Dispose();
    }

    private LoggingFeatureGateDiagnostics Create()
    {
        return new LoggingFeatureGateDiagnostics(_logger, _instruments, _time);
    }

    [Theory]
    [InlineData(true, "remote value applied", "success")]
    [InlineData(false, "no remote value, appsettings applies", "no_value")]
    public void RemoteFetch_Succeeded_LogsDebugAndCounts(bool hasValue, string message, string outcome)
    {
        using var refreshes = new MetricCollector<long>(_instruments.Refreshes);
        using var durations = new MetricCollector<double>(_instruments.FetchDuration);

        using (var scope = Create().BeginRemoteFetch(Search, "Http"))
        {
            _time.Advance(TimeSpan.FromMilliseconds(250));
            scope.Succeeded(hasValue);
        }

        var entry = _logger.Entries.ShouldHaveSingleItem();
        entry.Level.ShouldBe(LogLevel.Debug);
        entry.EventId.ShouldBe(new EventId(1001, "RemoteRefreshSucceeded"));
        entry.Message.ShouldContain("'Search'");
        entry.Message.ShouldContain(message);

        var refresh = refreshes.GetMeasurementSnapshot().ShouldHaveSingleItem();
        refresh.Value.ShouldBe(1);
        refresh.Tags["feature"].ShouldBe("Search");
        refresh.Tags["source"].ShouldBe("Http");
        refresh.Tags["outcome"].ShouldBe(outcome);
        durations.GetMeasurementSnapshot().ShouldHaveSingleItem().Value.ShouldBe(0.25, 0.0001);
    }

    [Fact]
    public void RemoteFetch_Failed_LogsWarningAndCountsAFailure()
    {
        using var refreshes = new MetricCollector<long>(_instruments.Refreshes);
        var exception = new HttpRequestException("500");

        using (var scope = Create().BeginRemoteFetch(Search, "Http"))
        {
            scope.Failed(exception, null);
        }

        var entry = _logger.Entries.ShouldHaveSingleItem();
        entry.Level.ShouldBe(LogLevel.Warning);
        entry.EventId.ShouldBe(new EventId(1002, "RemoteRefreshFailed"));
        entry.Exception.ShouldBeSameAs(exception);
        entry.Message.ShouldContain("the appsettings value applies");
        refreshes.GetMeasurementSnapshot().ShouldHaveSingleItem().Tags["outcome"].ShouldBe("failure");
    }

    [Fact]
    public void RemoteFetch_FailedWithLastKnownGood_LogsWarning1003()
    {
        using var refreshes = new MetricCollector<long>(_instruments.Refreshes);
        var exception = new HttpRequestException("500");

        using (var scope = Create().BeginRemoteFetch(Search, "Http"))
        {
            scope.Failed(exception, new DateTimeOffset(2026, 12, 6, 10, 0, 0, TimeSpan.Zero));
        }

        var entry = _logger.Entries.ShouldHaveSingleItem();
        entry.Level.ShouldBe(LogLevel.Warning);
        entry.EventId.ShouldBe(new EventId(1003, "LastKnownGoodKept"));
        entry.Exception.ShouldBeSameAs(exception);
        entry.Message.ShouldContain("the last remote value, received at 2026-12-06T10:00:00.0000000+00:00, is kept");
        refreshes.GetMeasurementSnapshot().ShouldHaveSingleItem().Tags["outcome"].ShouldBe("last_known_good");
    }

    [Fact]
    public void RemoteFetch_IsTracedAsAnActivity()
    {
        var activities = new ConcurrentQueue<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == FeatureGateInstruments.Name,
            Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activities.Enqueue
        };
        ActivitySource.AddActivityListener(listener);
        var feature =
            new FeatureName("Traced-" + Guid.NewGuid().ToString("N")); // other tests may run fetches in parallel

        using (var scope = Create().BeginRemoteFetch(feature, "Database"))
        {
            scope.Failed(new TimeoutException("slow"), null);
        }

        var activity = activities.Single(a => (string?)a.GetTagItem("featuregate.feature") == feature.Value);
        activity.OperationName.ShouldBe("FeatureGate remote fetch");
        activity.GetTagItem("featuregate.source").ShouldBe("Database");
        activity.GetTagItem("featuregate.outcome").ShouldBe("failure");
        activity.Status.ShouldBe(ActivityStatusCode.Error);
        activity.StatusDescription.ShouldBe("slow");
        activity.Events.ShouldContain(e => e.Name == "exception");
    }

    [Fact]
    public void FeatureEvaluated_CountsWithTypeAndVariant()
    {
        var diagnostics = Create();
        diagnostics.TracksEvaluations.ShouldBeFalse();
        using var evaluations = new MetricCollector<long>(_instruments.Evaluations);
        diagnostics.TracksEvaluations.ShouldBeTrue();

        diagnostics.FeatureEvaluated(Search, FeatureType.Selector, "2");
        diagnostics.FeatureEvaluated(new FeatureName("Theme"), FeatureType.StringSelector, null);

        var measurements = evaluations.GetMeasurementSnapshot();
        measurements.Count.ShouldBe(2);
        measurements[0].Tags["feature"].ShouldBe("Search");
        measurements[0].Tags["type"].ShouldBe("Selector");
        measurements[0].Tags["variant"].ShouldBe("2");
        measurements[1].Tags.ContainsKey("variant").ShouldBeFalse();
    }

    [Fact]
    public void CatalogReloadRejected_LogsError()
    {
        Create().CatalogReloadRejected(new InvalidOperationException("bad"));

        var entry = _logger.Entries.ShouldHaveSingleItem();
        entry.Level.ShouldBe(LogLevel.Error);
        entry.EventId.ShouldBe(new EventId(1004, "CatalogReloadRejected"));
    }

    [Fact]
    public void FeatureExpired_LogsWarning()
    {
        Create().FeatureExpired(Search, new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero));

        var entry = _logger.Entries.ShouldHaveSingleItem();
        entry.Level.ShouldBe(LogLevel.Warning);
        entry.EventId.ShouldBe(new EventId(1005, "FeatureExpired"));
        entry.Message.ShouldContain("feature 'Search' expired on 2027-01-01T00:00:00.0000000+00:00");
    }

    [Fact]
    public void ChangedHandlerFailed_LogsError1006()
    {
        var exception = new InvalidOperationException("boom");

        Create().ChangedHandlerFailed(exception);

        var entry = _logger.Entries.ShouldHaveSingleItem();
        entry.Level.ShouldBe(LogLevel.Error);
        entry.EventId.ShouldBe(new EventId(1006, "ChangedHandlerFailed"));
        entry.Exception.ShouldBeSameAs(exception);
    }

    [Fact]
    public void WithoutDependencies_DoesNotThrow()
    {
        var diagnostics = new LoggingFeatureGateDiagnostics();

        Should.NotThrow(() =>
        {
            using (var scope = diagnostics.BeginRemoteFetch(Search, "Http"))
            {
                scope.Succeeded(true);
            }

            using (var scope = diagnostics.BeginRemoteFetch(Search, "Http"))
            {
                scope.Failed(new InvalidOperationException(), null);
            }

            diagnostics.FeatureEvaluated(Search, FeatureType.Boolean, "true");
            diagnostics.CatalogReloadRejected(new InvalidOperationException());
            diagnostics.FeatureExpired(Search, DateTimeOffset.UnixEpoch);
            diagnostics.ChangedHandlerFailed(new InvalidOperationException());
        });
    }

    private sealed class RecordingLogger : ILogger<LoggingFeatureGateDiagnostics>
    {
        public List<(LogLevel Level, EventId EventId, string Message, Exception? Exception)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return true;
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Entries.Add((logLevel, eventId, formatter(state, exception), exception));
        }
    }
}
