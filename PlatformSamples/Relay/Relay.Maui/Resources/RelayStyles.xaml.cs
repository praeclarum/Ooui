using Microsoft.Maui.Controls;

namespace Relay.Maui.Resources;

public partial class RelayStyles : ResourceDictionary
{
    public RelayStyles() => this.LoadFromXaml(typeof(RelayStyles));
}
