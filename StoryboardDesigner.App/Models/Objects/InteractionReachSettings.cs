using System.Globalization;

namespace StoryboardDesigner.App.Models;

/// <summary>Validation for optional Base reach defaults; blank remains distinct from zero.</summary>
public static class InteractionReachSettings
{
    public static bool IsReachKey(string key) => string.Equals(key, "horizontalReach", StringComparison.OrdinalIgnoreCase)
        || string.Equals(key, "verticalReach", StringComparison.OrdinalIgnoreCase);

    public static bool IsValid(double? value) => value is null || (double.IsFinite(value.Value) && value >= 0);

    public static bool TryParse(string? text, out double? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(text)) return true;
        if (!double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            || !IsValid(number)) return false;
        value = number;
        return true;
    }
}
