using System.Globalization;
using System.Reflection;
using System.Text;

namespace Ooui.Maui;

/// <summary>Options of the Ooui backend, set with <c>UseOoui(options => ...)</c>.</summary>
public sealed class OouiOptions
{
    /// <summary>
    /// The folder, relative to the page, that serves the font files registered with <c>ConfigureFonts</c>.
    /// <c>fonts.AddFont("Fraunces.woff2", "Fraunces")</c> loads <c>fonts/Fraunces.woff2</c> by default.
    /// Browsers load .woff2, .woff, .ttf and .otf files.
    /// </summary>
    public string FontsPath { get; set; } = "fonts/";

    /// <summary>
    /// Weight ranges of variable fonts by alias, such as <c>["DMSans"] = (100, 1000)</c>. With a range the browser
    /// draws <c>FontAttributes.Bold</c> from the font's weight axis; a font without an entry is treated as a single
    /// weight, which the browser makes bold synthetically.
    /// </summary>
    public IDictionary<string, (int Minimum, int Maximum)> VariableFontWeights { get; } = new Dictionary<string, (int, int)>(StringComparer.Ordinal);
}

/// <summary>
/// Records the fonts of <c>ConfigureFonts</c>. The browser loads them itself: every session gets an
/// <c>@font-face</c> rule per font, whose family is the alias, so <c>FontFamily="Alias"</c> works as on other platforms.
/// </summary>
public sealed class OouiFontRegistrar : IFontRegistrar
{
    readonly object gate = new();
    readonly List<(string File, string Alias)> fonts = [];

    /// <summary>The registered fonts, as file name and family alias.</summary>
    public IReadOnlyList<(string File, string Alias)> Fonts
    {
        get
        {
            lock (gate)
                return fonts.ToArray();
        }
    }

    public void Register(string filename, string? alias, Assembly assembly) => Register(filename, alias);

    public void Register(string filename, string? alias)
    {
        ArgumentException.ThrowIfNullOrEmpty(filename);
        var family = string.IsNullOrEmpty(alias) ? Path.GetFileNameWithoutExtension(filename) : alias;
        lock (gate)
        {
            fonts.RemoveAll(font => font.Alias == family);
            fonts.Add((filename, family));
        }
    }

    public string? GetFont(string font)
    {
        lock (gate)
            return fonts.FirstOrDefault(entry => entry.Alias == font || entry.File == font).Alias;
    }

    /// <summary>The <c>@font-face</c> rules for the registered fonts, or an empty string without fonts.</summary>
    public string CreateStyleSheet(OouiOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var css = new StringBuilder();
        var folder = string.IsNullOrEmpty(options.FontsPath) || options.FontsPath.EndsWith('/') ? options.FontsPath : options.FontsPath + "/";
        foreach (var (file, alias) in Fonts)
        {
            // No quotes anywhere: the rules are the text of a style element, and quotes could be HTML-encoded.
            css.Append("@font-face{font-family:").Append(CssIdentifier(alias))
               .Append(";src:url(").Append(CssUrl(folder + file)).Append(");font-display:swap");
            if (options.VariableFontWeights.TryGetValue(alias, out var weights))
                css.Append(";font-weight:")
                   .Append(weights.Minimum.ToString(CultureInfo.InvariantCulture)).Append(' ')
                   .Append(weights.Maximum.ToString(CultureInfo.InvariantCulture));
            css.Append('}');
        }
        return css.ToString();
    }

    static string CssIdentifier(string value)
    {
        var builder = new StringBuilder();
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            var plain = char.IsAsciiLetter(c) || c is '_' || c > 0x7F || (i > 0 && (char.IsAsciiDigit(c) || c is '-'));
            if (plain)
                builder.Append(c);
            else
                builder.Append('\\').Append(((int)c).ToString("x", CultureInfo.InvariantCulture)).Append(' ');
        }
        return builder.ToString();
    }

    static string CssUrl(string value)
    {
        var builder = new StringBuilder();
        foreach (var c in value)
        {
            if (c is ' ' or '"' or '\'' or '(' or ')' or '\\' or '<' or '>' or '&' || char.IsControl(c))
                builder.Append('%').Append(((int)c).ToString("X2", CultureInfo.InvariantCulture));
            else
                builder.Append(c);
        }
        return builder.ToString();
    }
}

/// <summary>A <c>style</c> element with fixed CSS text.</summary>
sealed class StyleSheetElement : Element
{
    public StyleSheetElement(string css) : base("style") => Text = css;

    protected override bool HtmlNeedsFullEndElement => true;
}
