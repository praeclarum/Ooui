using System.Globalization;
using Microsoft.Maui.Controls;

namespace Aurora.Maui;

/// <summary>
/// Glyphs of the Lucide icon font (ISC license), registered as the "Lucide" font. The font in the web host
/// is a subset that contains exactly these icons.
/// </summary>
public static class Icons
{
    public const string FontFamily = "Lucide";

    public const string Sparkle = "\ue47e";
    public const string Search = "\ue151";
    public const string Clock = "\ue087";
    public const string Sun = "\ue178";
    public const string ArrowUpRight = "\ue04d";
    public const string ArrowLeft = "\ue048";
    public const string Heart = "\ue0f2";
    public const string Snowflake = "\ue165";
    public const string Waves = "\ue283";
    public const string Car = "\ue1d5";
    public const string Leaf = "\ue2de";
    public const string Sunrise = "\ue179";
    public const string Utensils = "\ue2f6";
    public const string Footprints = "\ue3b9";
    public const string Sailboat = "\ue37e";
    public const string House = "\ue0f5";
    public const string Coffee = "\ue096";
    public const string Mountain = "\ue231";
    public const string Trees = "\ue2f5";
    public const string Minus = "\ue11c";
    public const string Plus = "\ue13d";
    public const string Users = "\ue1a4";
    public const string Star = "\ue176";
    public const string Check = "\ue06c";

    static readonly Dictionary<string, string> byName = new(StringComparer.OrdinalIgnoreCase)
    {
        ["sparkle"] = Sparkle,
        ["search"] = Search,
        ["clock"] = Clock,
        ["sun"] = Sun,
        ["arrow-up-right"] = ArrowUpRight,
        ["arrow-left"] = ArrowLeft,
        ["heart"] = Heart,
        ["snowflake"] = Snowflake,
        ["waves"] = Waves,
        ["car"] = Car,
        ["leaf"] = Leaf,
        ["sunrise"] = Sunrise,
        ["utensils"] = Utensils,
        ["footprints"] = Footprints,
        ["sailboat"] = Sailboat,
        ["house"] = House,
        ["coffee"] = Coffee,
        ["mountain"] = Mountain,
        ["trees"] = Trees,
        ["minus"] = Minus,
        ["plus"] = Plus,
        ["users"] = Users,
        ["star"] = Star,
        ["check"] = Check,
    };

    /// <summary>The glyph for an icon name such as "arrow-up-right", or an empty string for an unknown name.</summary>
    public static string FromName(string? name) =>
        name is not null && byName.TryGetValue(name, out var glyph) ? glyph : string.Empty;
}

/// <summary>Turns an icon name from the app's data, such as an experience's "waves", into its glyph.</summary>
public sealed class IconConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => Icons.FromName(value as string);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
