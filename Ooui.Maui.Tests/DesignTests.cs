using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Hosting;
using Microsoft.Maui.Hosting;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Ooui.Maui.Tests;

using Button = Microsoft.Maui.Controls.Button;
using Image = Microsoft.Maui.Controls.Image;
using Label = Microsoft.Maui.Controls.Label;

/// <summary>
/// What a designed page needs from the controls themselves: app fonts, icon fonts in buttons, inputs without
/// the browser frame, accessibility semantics, and style values that can be removed again.
/// </summary>
[TestClass]
public sealed class DesignTests
{
    static MauiApp app = null!;

    [ClassInitialize]
    public static void Initialize(TestContext context)
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<FontApplication>();
        builder.UseOoui(options =>
        {
            options.FontsPath = "assets/fonts";
            options.VariableFontWeights["Fraunces"] = (100, 900);
        });
        builder.ConfigureFonts(fonts =>
        {
            fonts.AddFont("Fraunces.woff2", "Fraunces");
            fonts.AddFont("Lucide Icons.woff2", "Lucide");
        });
        app = builder.Build();
    }

    static (IMauiContext Context, IServiceScope Scope) CreateContext()
    {
        var scope = app.Services.CreateScope();
        return (new MauiContext(scope.ServiceProvider), scope);
    }

    [TestMethod]
    public void ConfiguredFontsBecomeFontFaces()
    {
        var application = (IApplication)app.Services.GetService(typeof(IApplication))!;
        var (context, scope) = CreateContext();
        using (scope)
        {
            var session = (OouiMauiSession)application.ToOouiElement(context);
            try
            {
                var css = session.Children.Last().Text;
                StringAssert.Contains(css, "@font-face{font-family:Fraunces;src:url(assets/fonts/Fraunces.woff2);font-display:swap;font-weight:100 900}");
                StringAssert.Contains(css, "@font-face{font-family:Lucide;src:url(assets/fonts/Lucide%20Icons.woff2);font-display:swap}");
            }
            finally
            {
                session.Dispose();
            }
        }
    }

    [TestMethod]
    public void ButtonShowsAFontImageSourceBesideItsText()
    {
        var (context, scope) = CreateContext();
        using (scope)
        {
            var button = new Button
            {
                Text = "Entdecken",
                ImageSource = new FontImageSource { Glyph = "", FontFamily = "Lucide", Size = 18 },
                ContentLayout = new Button.ButtonContentLayout(Button.ButtonContentLayout.ImagePosition.Right, 8),
            };
            var element = (Ooui.Button)button.ToOouiElement(context);
            var glyph = (Span)element.Children[0];

            Assert.AreEqual(2, element.Children.Count);
            Assert.AreEqual("", glyph.Text);
            Assert.AreEqual("Lucide", glyph.Style.FontFamily);
            Assert.AreEqual("18px", glyph.Style["font-size"]);
            Assert.AreEqual("Entdecken", ((Span)element.Children[1]).Text);
            Assert.AreEqual("inline-flex", element.Style.Display);
            Assert.AreEqual("row-reverse", element.Style["flex-direction"]);
            Assert.AreEqual("8px", element.Style["gap"]);

            button.ImageSource = null;
            Assert.AreEqual("Entdecken", element.Text);
            Assert.AreEqual(1, element.Children.Count);
        }
    }

    [TestMethod]
    public void InputWithABackgroundLosesTheBrowserFrame()
    {
        var (context, scope) = CreateContext();
        using (scope)
        {
            var search = new SearchBar();
            var input = (TextInput)search.ToOouiElement(context);
            Assert.AreEqual("inherit", input.Style["border"], "Without a background the browser look stays.");

            search.BackgroundColor = Microsoft.Maui.Graphics.Colors.Transparent;
            Assert.AreEqual("none", input.Style["border"]);
            Assert.AreEqual("none", input.Style["appearance"]);
            StringAssert.EndsWith((string)input.Style.BackgroundColor, "00", "A transparent background has alpha 0.");
            Assert.AreEqual("inherit", input.Style.FontFamily);
        }
    }

    [TestMethod]
    public void SemanticPropertiesBecomeAccessibilityAttributes()
    {
        var (context, scope) = CreateContext();
        using (scope)
        {
            var title = new Label { Text = "Island" };
            SemanticProperties.SetHeadingLevel(title, SemanticHeadingLevel.Level2);
            SemanticProperties.SetHint(title, "Opens the journey");
            var span = (Span)title.ToOouiElement(context);
            Assert.AreEqual("heading", span.GetStringAttribute("role", ""));
            Assert.AreEqual("2", span.GetStringAttribute("aria-level", ""));
            Assert.AreEqual("Opens the journey", span.GetStringAttribute("aria-description", ""));

            SemanticProperties.SetHeadingLevel(title, SemanticHeadingLevel.None);
            Assert.IsNull(span.GetAttribute("role"));

            var photo = new Image { Source = "iceland.webp" };
            var img = (Ooui.Image)photo.ToOouiElement(context);
            Assert.AreEqual("", img.GetStringAttribute("alt", "missing"), "An image without a description is decoration.");
            SemanticProperties.SetDescription(photo, "Glacier lagoon at dawn");
            Assert.AreEqual("Glacier lagoon at dawn", img.GetStringAttribute("alt", ""));

            var page = new ContentPage { Title = "Aurora" };
            var pageElement = (Div)page.ToOouiElement(context);
            Assert.AreEqual("Aurora", pageElement.GetStringAttribute("aria-label", ""), "A title label is not removed by empty semantics.");
        }
    }

    [TestMethod]
    public void BackgroundColorAndMissingStrokesPaintLikeMaui()
    {
        var (context, scope) = CreateContext();
        using (scope)
        {
            var button = new Button { Text = "Los", BackgroundColor = Microsoft.Maui.Graphics.Colors.Blue };
            var element = (Ooui.Button)button.ToOouiElement(context);
            Assert.AreEqual("#0000FFFF", element.Style.BackgroundColor, "BackgroundColor without a Background brush.");
            Assert.AreEqual("none", element.Style.BorderStyle, "No stroke, no browser button border.");

            var frame = new Border { BackgroundColor = Microsoft.Maui.Graphics.Colors.Beige, Content = new Label() };
            var frameElement = (Div)frame.ToOouiElement(context);
            Assert.AreEqual("none", frameElement.Style.BorderStyle, "A Border without a Stroke has no outline.");
            frame.Stroke = Microsoft.Maui.Graphics.Colors.Red;
            Assert.AreEqual("solid", frameElement.Style.BorderStyle);

            var overlay = new BoxView { Background = new LinearGradientBrush(new GradientStopCollection
            {
                new GradientStop(Microsoft.Maui.Graphics.Colors.Black, 0),
                new GradientStop(Microsoft.Maui.Graphics.Colors.White, 1),
            }) };
            var overlayElement = (Div)overlay.ToOouiElement(context);
            StringAssert.StartsWith((string)overlayElement.Style["background-image"], "linear-gradient(");
        }
    }

    [TestMethod]
    public void LabelsKeepLineBreaksAndTruncateLikeMaui()
    {
        var (context, scope) = CreateContext();
        using (scope)
        {
            var label = new Label { Text = "Go somewhere\nthat moves you." };
            var span = (Span)label.ToOouiElement(context);
            Assert.AreEqual("pre-line", span.Style["white-space"]);

            label.LineBreakMode = LineBreakMode.TailTruncation;
            Assert.AreEqual("pre", span.Style["white-space"]);
            Assert.AreEqual("ellipsis", span.Style["text-overflow"]);

            label.LineBreakMode = LineBreakMode.WordWrap;
            label.MaxLines = 2;
            Assert.AreEqual("-webkit-box", span.Style.Display);
            Assert.AreEqual(2, span.Style["-webkit-line-clamp"]);
        }
    }

    [TestMethod]
    public void RemovedStyleValueIsClearedNotInherited()
    {
        var div = new Div();
        var messages = new List<Message>();
        div.MessageSent += messages.Add;

        div.Style["box-shadow"] = "0 4px 12px black";
        div.Style["box-shadow"] = null;

        var last = messages.Last();
        Assert.AreEqual("style.boxShadow", last.Key);
        Assert.AreEqual("", last.Value);
    }

    sealed class FontApplication : Application
    {
        protected override Microsoft.Maui.Controls.Window CreateWindow(IActivationState? activationState) =>
            new(new ContentPage { Content = new Label { Text = "Aurora", FontFamily = "Fraunces" } });
    }
}
