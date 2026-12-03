namespace CommMgrDashboard.Infrastructure;

/// <summary>
/// Extension methods for rendering milliseconds as a duration.
/// </summary>
public static class MillisecondsExtensions
{
    /// <summary>
    /// Formats milliseconds as a readable duration, such as "1m 5s" or "250ms".
    /// </summary>
    public static string Humanize(this double? ms)
    {
        if (ms == null) return "";
        var duration = TimeSpan.FromMilliseconds(ms.Value);

        var result = $"{(duration.TotalHours >= 1 ? $"{(int)duration.TotalHours}h " : "")}" +
                     $"{(duration.TotalMinutes >= 1 ? $"{duration.Minutes}m " : "")}" +
                     $"{(duration.TotalSeconds >= 1 ? $"{duration.Seconds}s " : "")}" +
                     $"{(duration.TotalMilliseconds < 1000 ? $"{duration.Milliseconds}ms" : "")}";

        return result.Trim();
    }
}
