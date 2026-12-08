using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using Microsoft.Maui.Controls.Hosting;
using Microsoft.Maui.Hosting;
using Ooui;
using Ooui.Maui;
using Ooui.Maui.Essentials;
using Relay.Maui;

namespace Relay.Ooui.Wasm;

[SupportedOSPlatform("browser")]
public static partial class Program
{
    public static void Main()
    {
        UI.ServerEnabled = false;
        WebAssemblyRuntime.SendMessages = Bridge.SendMessages;
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();
        builder.UseOoui(options => options.VariableFontWeights["Inter"] = (100, 900));
        // FilePicker, Clipboard, Share, Preferences, Connectivity, … in the browser. Before Build: the app reads
        // AppInfo (the system theme) as soon as it is created.
        builder.UseOouiEssentials();
        builder.ConfigureFonts(fonts =>
        {
            fonts.AddFont("Inter.woff2", "Inter");
            fonts.AddFont("Lucide.woff2", Icons.FontFamily);
        });
        builder.Services.AddRelayApp();
        OouiDialogs.AccentColor = "#3b5bdb";
        builder.Build().Publish("/");
    }

    [JSExport]
    public static void StartSession(string sessionId, string path, string initialSize) =>
        UI.StartWebAssemblySession(sessionId, path, initialSize);

    [JSExport]
    public static void ReceiveMessageJson(string sessionId, string json) =>
        UI.ReceiveWebAssemblySessionMessageJson(sessionId, json);
}
