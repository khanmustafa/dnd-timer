using System.Text.RegularExpressions;

namespace DndTimer;

public static partial class DurationText
{
    [GeneratedRegex(@"^(?:(\d+)\s*h(?:ours?)?)?\s*(?:(\d+)\s*m(?:in(?:ute)?s?)?)?$", RegexOptions.IgnoreCase)]
    private static partial Regex HoursMinutesPattern();

    public static bool TryParse(string? text, out int totalMinutes)
    {
        totalMinutes = 0;
        var value = text?.Trim();
        if (string.IsNullOrWhiteSpace(value)) return false;
        if (int.TryParse(value, out totalMinutes)) return true;

        var match = HoursMinutesPattern().Match(value);
        if (!match.Success || (!match.Groups[1].Success && !match.Groups[2].Success)) return false;
        var hours = match.Groups[1].Success && long.TryParse(match.Groups[1].Value, out var parsedHours) ? parsedHours : 0;
        var minutes = match.Groups[2].Success && long.TryParse(match.Groups[2].Value, out var parsedMinutes) ? parsedMinutes : 0;
        if (hours > int.MaxValue / 60L || minutes > int.MaxValue) return false;
        var combined = hours * 60 + minutes;
        if (combined > int.MaxValue) return false;
        totalMinutes = (int)combined;
        return true;
    }

    public static string Format(int totalMinutes)
    {
        if (totalMinutes < 60) return $"{totalMinutes}m";
        var hours = totalMinutes / 60;
        var minutes = totalMinutes % 60;
        return minutes == 0 ? $"{hours}h" : $"{hours}h {minutes}m";
    }
}
