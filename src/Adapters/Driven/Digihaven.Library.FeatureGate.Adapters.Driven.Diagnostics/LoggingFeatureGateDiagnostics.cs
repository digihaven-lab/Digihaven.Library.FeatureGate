using System.Diagnostics;
using Digihaven.Library.FeatureGate.Application.Ports.Driven;
using Digihaven.Library.FeatureGate.Domain.Features;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Digihaven.Library.FeatureGate.Adapters.Driven.Diagnostics;

/// <summary>
///     Reports diagnostics as logs (<c>ILogger</c>; nothing is written without logging), metrics and traces
///     (<see cref="FeatureGateInstruments" />; nothing is recorded without a listener). Log messages are source-generated
///     (<c>[LoggerMessage]</c>), each with a stable <see cref="EventId" />, documented in the README. The class name is
///     the log
///     category, so it doesn't change.
/// </summary>
internal sealed partial class LoggingFeatureGateDiagnostics : IFeatureGateDiagnostics
{
    private readonly FeatureGateInstruments _instruments;
    private readonly ILogger _logger;
    private readonly TimeProvider _time;

    public LoggingFeatureGateDiagnostics(
        ILogger<LoggingFeatureGateDiagnostics>? logger = null,
        FeatureGateInstruments? instruments = null,
        TimeProvider? time = null)
    {
        _logger = (ILogger?)logger ?? NullLogger.Instance;
        _instruments = instruments ?? FeatureGateInstruments.Shared;
        _time = time ?? TimeProvider.System;
    }

    public bool TracksEvaluations => _instruments.Evaluations.Enabled;

    public IRemoteFetchScope BeginRemoteFetch(FeatureName feature, string source)
    {
        return new RemoteFetchScope(this, feature.Value, source);
    }

    public void FeatureEvaluated(FeatureName feature, FeatureType type, string? variant)
    {
        var tags = new TagList { { "feature", feature.Value }, { "type", type.ToString() } };
        if (variant is not null)
        {
            tags.Add("variant", variant);
        }

        _instruments.Evaluations.Add(1, tags);
    }

    public void CatalogReloadRejected(Exception exception)
    {
        LogCatalogReloadRejected(_logger, exception);
    }

    public void FeatureExpired(FeatureName feature, DateTimeOffset expiresOn)
    {
        LogFeatureExpired(_logger, feature.Value, expiresOn);
    }

    public void ChangedHandlerFailed(Exception exception)
    {
        LogChangedHandlerFailed(_logger, exception);
    }

    [LoggerMessage(
        EventId = FeatureGateEventIds.RemoteRefreshSucceeded,
        EventName = nameof(FeatureGateEventIds.RemoteRefreshSucceeded),
        Level = LogLevel.Debug,
        Message = "FeatureGate: remote refresh of '{Feature}' from '{Source}' succeeded ({Outcome}).")]
    private static partial void
        LogRemoteRefreshSucceeded(ILogger logger, string feature, string source, string outcome);

    [LoggerMessage(
        EventId = FeatureGateEventIds.RemoteRefreshFailed,
        EventName = nameof(FeatureGateEventIds.RemoteRefreshFailed),
        Level = LogLevel.Warning,
        Message = "FeatureGate: remote refresh of '{Feature}' from '{Source}' failed; the appsettings value applies.")]
    private static partial void LogRemoteRefreshFailed(ILogger logger, Exception exception, string feature,
        string source);

    [LoggerMessage(
        EventId = FeatureGateEventIds.LastKnownGoodKept,
        EventName = nameof(FeatureGateEventIds.LastKnownGoodKept),
        Level = LogLevel.Warning,
        Message =
            "FeatureGate: remote refresh of '{Feature}' from '{Source}' failed; the last remote value, received at {FetchedAt:O}, is kept.")]
    private static partial void LogLastKnownGoodKept(ILogger logger, Exception exception, string feature, string source,
        DateTimeOffset fetchedAt);

    [LoggerMessage(
        EventId = FeatureGateEventIds.CatalogReloadRejected,
        EventName = nameof(FeatureGateEventIds.CatalogReloadRejected),
        Level = LogLevel.Error,
        Message =
            "FeatureGate: the reloaded configuration is invalid and was ignored; the previous configuration stays active.")]
    private static partial void LogCatalogReloadRejected(ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = FeatureGateEventIds.FeatureExpired,
        EventName = nameof(FeatureGateEventIds.FeatureExpired),
        Level = LogLevel.Warning,
        Message =
            "FeatureGate: feature '{Feature}' expired on {ExpiresOn:O}; its ExpiredValue is returned. Remove it from the code and the configuration.")]
    private static partial void LogFeatureExpired(ILogger logger, string feature, DateTimeOffset expiresOn);

    [LoggerMessage(
        EventId = FeatureGateEventIds.ChangedHandlerFailed,
        EventName = nameof(FeatureGateEventIds.ChangedHandlerFailed),
        Level = LogLevel.Error,
        Message = "FeatureGate: a handler of IFeatureGate.Changed threw; the other handlers still ran.")]
    private static partial void LogChangedHandlerFailed(ILogger logger, Exception exception);

    /// <summary>Times one fetch, traces it as an activity, then logs and counts its outcome.</summary>
    private sealed class RemoteFetchScope : IRemoteFetchScope
    {
        private readonly Activity? _activity;
        private readonly string _feature;
        private readonly LoggingFeatureGateDiagnostics _owner;
        private readonly string _source;
        private readonly long _startedAt;

        public RemoteFetchScope(LoggingFeatureGateDiagnostics owner, string feature, string source)
        {
            _owner = owner;
            _feature = feature;
            _source = source;
            _startedAt = owner._time.GetTimestamp();
            _activity = FeatureGateInstruments.ActivitySource.StartActivity("FeatureGate remote fetch");
            _activity?.SetTag("featuregate.feature", feature);
            _activity?.SetTag("featuregate.source", source);
        }

        public void Succeeded(bool hasValue)
        {
            LogRemoteRefreshSucceeded(
                _owner._logger,
                _feature,
                _source,
                hasValue ? "remote value applied" : "no remote value, appsettings applies");
            Record(hasValue ? "success" : "no_value");
        }

        public void Failed(Exception exception, DateTimeOffset? lastKnownGoodFetchedAt)
        {
            if (lastKnownGoodFetchedAt is { } fetchedAt)
            {
                LogLastKnownGoodKept(_owner._logger, exception, _feature, _source, fetchedAt);
            }
            else
            {
                LogRemoteRefreshFailed(_owner._logger, exception, _feature, _source);
            }

            _activity?.SetStatus(ActivityStatusCode.Error, exception.Message);
            _activity?.AddException(exception);
            Record(lastKnownGoodFetchedAt is null ? "failure" : "last_known_good");
        }

        public void Dispose()
        {
            _activity?.Dispose();
        }

        private void Record(string outcome)
        {
            var tags = new TagList { { "feature", _feature }, { "source", _source }, { "outcome", outcome } };
            _activity?.SetTag("featuregate.outcome", outcome);
            _owner._instruments.Refreshes.Add(1, tags);
            _owner._instruments.FetchDuration.Record(_owner._time.GetElapsedTime(_startedAt).TotalSeconds, tags);
        }
    }
}
