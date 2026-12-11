using Microsoft.Maui.Controls;

namespace Ooui.Maui.Handlers;

static class ImageSources
{
    public static string? ToUrl(ImageSource? source) => source switch
    {
        UriImageSource uri => uri.Uri.ToString(),
        FileImageSource file when Uri.TryCreate(file.File, UriKind.Absolute, out var uri) && uri.IsAbsoluteUri => uri.ToString(),
        // A file name is resolved by the browser against the page, like fonts/, so an app published under a
        // sub-path (/apps/aurora/) finds its images next to its index.html. A leading slash keeps meaning the site root.
        FileImageSource file => file.File,
        _ => null,
    };

    /// <summary>
    /// An icon for a button or tab: a <see cref="FontImageSource"/> becomes its glyph in its font (in the text color
    /// unless it names one), any other source an image one and a quarter lines high.
    /// </summary>
    public static Element? CreateIcon(Microsoft.Maui.Controls.ImageSource? source)
    {
        switch (source)
        {
            case Microsoft.Maui.Controls.FontImageSource font when !string.IsNullOrEmpty(font.Glyph):
                var glyph = new Span { Text = font.Glyph };
                glyph.SetAttribute("aria-hidden", "true");
                glyph.Style.FontFamily = string.IsNullOrEmpty(font.FontFamily) ? "inherit" : font.FontFamily;
                OouiStyle.SetDimension(glyph.Style, "font-size", font.Size);
                glyph.Style["line-height"] = "1";
                glyph.Style["font-style"] = "normal";
                glyph.Style["font-weight"] = "normal";
                glyph.Style.Color = OouiStyle.ToCss(font.Color);
                return glyph;
            case not null when ImageSources.ToUrl(source) is { } url:
                var image = new Image { Source = url };
                image.SetAttribute("alt", "");
                image.Style["height"] = "1.25em";
                return image;
            default:
                return null;
        }
    }
}
