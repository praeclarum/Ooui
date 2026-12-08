using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using Aurora.Maui;
using Microsoft.Maui.Controls.Hosting;
using Microsoft.Maui.Hosting;
using Ooui;
using Ooui.Maui;

namespace Aurora.Ooui.Wasm;

[SupportedOSPlatform("browser")]
public static partial class Program
{
    public static void Main()
    {
        UI.ServerEnabled = false;
        WebAssemblyRuntime.SendMessages = Bridge.SendMessages;
        RelativeImageSourceConverter.DocumentBaseUri = Bridge.GetDocumentBaseUri();
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();
        builder.UseOoui(options =>
        {
            // Both text fonts are variable, so bold comes from their weight axis.
            options.VariableFontWeights["Fraunces"] = (100, 900);
            options.VariableFontWeights["DMSans"] = (100, 1000);
        });
        // The files are in wwwroot/fonts; Ooui turns every registration into an @font-face rule.
        builder.ConfigureFonts(fonts =>
        {
            fonts.AddFont("Fraunces.woff2", "Fraunces");
            fonts.AddFont("DMSans.woff2", "DMSans");
            fonts.AddFont("Lucide.woff2", Icons.FontFamily);
        });
        builder.Services.AddAuroraApp();
        builder.Build().Publish("/");
    }

    [JSExport]
    public static void StartSession(string sessionId, string path, string initialSize) =>
        UI.StartWebAssemblySession(sessionId, path, initialSize);

    [JSExport]
    public static void ReceiveMessageJson(string sessionId, string json) =>
        UI.ReceiveWebAssemblySessionMessageJson(sessionId, json);
}
