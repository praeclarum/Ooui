using System.Globalization;
using Microsoft.Maui.Controls;

namespace Aurora.Maui.Resources;

public partial class AuroraStyles : ResourceDictionary
{
    public AuroraStyles()
    {
        Add("RelativeImageSource", new RelativeImageSourceConverter());
        Add("IconGlyph", new IconConverter());
        this.LoadFromXaml(typeof(AuroraStyles));
    }
}
