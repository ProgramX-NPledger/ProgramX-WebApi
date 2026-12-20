using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ProgramX.Platform.Osm;

/// <summary>Defensive readers: only named properties are ever read, so unexpected upstream fields (including personal data) are ignored.</summary>
internal static partial class OsmJson
{
    public static JsonElement? Prop(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) ? value : null;

    public static JsonElement? Path(JsonElement element, params string[] names)
    {
        JsonElement? current = element;
        foreach (var name in names)
        {
            if (current is null)
            {
                return null;
            }
            current = Prop(current.Value, name);
        }
        return current;
    }

    public static string? Str(JsonElement? element) => element switch
    {
        { ValueKind: JsonValueKind.String } e => e.GetString(),
        { ValueKind: JsonValueKind.Number } e => e.GetRawText(),
        _ => null
    };

    public static bool? Bool(JsonElement? element) => element switch
    {
        { ValueKind: JsonValueKind.True } => true,
        { ValueKind: JsonValueKind.False } => false,
        { ValueKind: JsonValueKind.String } e => e.GetString() switch { "1" or "true" => true, "0" or "false" => false, _ => null },
        { ValueKind: JsonValueKind.Number } e when e.TryGetInt32(out var n) => n != 0,
        _ => null
    };

    public static int? Int(JsonElement? element) =>
        int.TryParse(Str(element), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : null;

    public static long? Long(JsonElement? element) =>
        long.TryParse(Str(element), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : null;

    public static DateOnly? Date(string? value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    public static TimeOnly? Time(string? value) =>
        TimeOnly.TryParseExact(value, ["HH:mm:ss", "HH:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) ? time : null;

    public static string? Colour(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }
        var trimmed = value.Trim().TrimStart('#');
        return ColourPattern().IsMatch(trimmed) ? "#" + trimmed.ToUpperInvariant() : null;
    }

    public static string? PlainText(string? html, int maxLength = 4000)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return null;
        }
        var text = LineBreakPattern().Replace(html, "\n");
        text = TagPattern().Replace(text, string.Empty);
        text = WebUtility.HtmlDecode(text);
        text = SpacePattern().Replace(text, " ").Replace(" \n", "\n").Replace("\n ", "\n").Trim();
        if (text.Length == 0)
        {
            return null;
        }
        return text.Length > maxLength ? text[..maxLength] : text;
    }

    public static string SafeFileName(string? name)
    {
        var value = LastSegment(name);
        foreach (var invalid in System.IO.Path.GetInvalidFileNameChars())
        {
            value = value.Replace(invalid, '_');
        }
        value = value.Replace('"', '_').Trim();
        return value.Length == 0 ? "download" : value.Length > 200 ? value[..200] : value;
    }

    private static string LastSegment(string? name) => string.IsNullOrEmpty(name) ? string.Empty : name.Replace('\\', '/').Split('/').Last();

    [GeneratedRegex("^[0-9A-Fa-f]{6}$")]
    private static partial Regex ColourPattern();

    [GeneratedRegex("<\\s*(br\\s*/?|/p|/div|/li|/h[1-6])\\s*>", RegexOptions.IgnoreCase)]
    private static partial Regex LineBreakPattern();

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex TagPattern();

    [GeneratedRegex("[ \\t\\r\\f]+")]
    private static partial Regex SpacePattern();
}
