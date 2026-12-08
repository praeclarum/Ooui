using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;

namespace Relay.Maui.Views;

/// <summary>The top of the flyout: the signed-in agent.</summary>
public sealed class FlyoutHeader : Grid
{
    public FlyoutHeader()
    {
        Padding = new Thickness(20, 22, 20, 14);
        ColumnSpacing = 12;
        ColumnDefinitions = [new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star)];
        var avatar = new Border
        {
            WidthRequest = 40,
            HeightRequest = 40,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 20 },
            Content = new Label { Text = "AL", FontAttributes = FontAttributes.Bold, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center },
        };
        avatar.SetAppThemeColor(BackgroundColorProperty, Color.FromArgb("#E8EDFF"), Color.FromArgb("#1F2A4D"));
        ((Label)avatar.Content).SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#3B5BDB"), Color.FromArgb("#7B93FF"));
        var name = new Label { Text = "Ava Lindqvist", FontAttributes = FontAttributes.Bold };
        var role = new Label { Text = "Support agent · Team Europe", FontSize = 12 };
        role.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#586174"), Color.FromArgb("#9AA4B5"));
        var text = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center, Children = { name, role } };
        this.Add(avatar, 0, 0);
        this.Add(text, 1, 0);
    }
}
