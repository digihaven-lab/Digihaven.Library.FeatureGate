namespace Digihaven.Library.FeatureGate.Domain.Behaviours;

/// <summary>Untyped schedule window, as read by an adapter.</summary>
internal sealed class RawScheduleWindow
{
    public RawScheduleWindow(string? from, string? to, string? value)
    {
        From = from;
        To = to;
        Value = value;
    }

    public string? From { get; }

    public string? To { get; }

    public string? Value { get; }
}
