using System.Globalization;
using System.Runtime.CompilerServices;

namespace Ooui.Maui;

/// <summary>
/// Maps <c>SemanticProperties</c> to HTML accessibility attributes: <c>HeadingLevel</c> to
/// <c>role="heading"</c> with <c>aria-level</c>, <c>Description</c> to <c>aria-label</c> (an image's
/// <c>alt</c>) and <c>Hint</c> to <c>aria-description</c>. An image without a description gets an empty
/// <c>alt</c>, so screen readers skip it as decoration, as they do on the other platforms.
/// Only attributes written here are removed again, so a page title's <c>aria-label</c> stays.
/// </summary>
internal static class OouiSemantics
{
    sealed class Written
    {
        public bool Label;
        public bool Hint;
        public bool Heading;
    }

    static readonly ConditionalWeakTable<Element, Written> written = new();

    public static void Apply(Element element, Semantics? semantics)
    {
        var state = written.GetOrCreateValue(element);
        var description = semantics?.Description;
        var hint = semantics?.Hint;
        var level = semantics?.HeadingLevel ?? SemanticHeadingLevel.None;

        if (element is Image)
            element.SetAttribute("alt", description ?? string.Empty);
        else
            state.Label = Write(element, "aria-label", description, state.Label);

        state.Hint = Write(element, "aria-description", hint, state.Hint);

        if (level != SemanticHeadingLevel.None)
        {
            element.SetAttribute("role", "heading");
            element.SetAttribute("aria-level", ((int)level).ToString(CultureInfo.InvariantCulture));
            state.Heading = true;
        }
        else if (state.Heading)
        {
            element.RemoveAttribute("role");
            element.RemoveAttribute("aria-level");
            state.Heading = false;
        }
    }

    static bool Write(Element element, string attribute, string? value, bool writtenBefore)
    {
        if (!string.IsNullOrEmpty(value))
        {
            element.SetAttribute(attribute, value);
            return true;
        }
        if (writtenBefore)
            element.RemoveAttribute(attribute);
        return false;
    }
}
