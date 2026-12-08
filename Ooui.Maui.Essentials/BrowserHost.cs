using System.Text.Json;

namespace Ooui.Maui.Essentials;

/// <summary>
/// Everything the Essentials need from the page: Web Storage, what the browser reports about itself, and the
/// few browser APIs behind file pickers, the clipboard and sharing. In WebAssembly it is JavaScript
/// (<see cref="JsBrowserHost"/>); tests pass a fake.
/// </summary>
interface IBrowserHost
{
    string? GetStorageItem(string key);
    void SetStorageItem(string key, string value);
    void RemoveStorageItem(string key);
    IReadOnlyList<string> GetStorageKeys(string prefix);

    BrowserSnapshot Snapshot { get; }

    /// <summary>Raised when the browser goes on- or offline, resizes, rotates or switches light and dark.</summary>
    event EventHandler<BrowserSnapshot>? SnapshotChanged;

    /// <summary>Follows a link the way a click on it would: a new tab for web pages, the handler app for mailto: and tel:.</summary>
    void Open(string url, bool newTab);

    void Download(string fileName, string contentType, byte[] data);
    void OpenFile(string contentType, byte[] data);

    /// <summary>Shows the browser's file dialog. An empty list means the user cancelled.</summary>
    Task<IReadOnlyList<PickedFile>> PickFilesAsync(string accept, bool multiple, string? capture);

    Task WriteClipboardAsync(string text);
    Task<string?> ReadClipboardAsync();

    Task<ShareOutcome> ShareAsync(string? title, string? text, string? url, IReadOnlyList<PickedFile> files);

    Task<bool> SetWakeLockAsync(bool on);

    /// <summary>Reads a file next to the page (in wwwroot), or null when the server has none.</summary>
    Task<byte[]?> FetchAsync(string relativeUrl);
}

/// <summary>A file the user picked, as the browser handed it over.</summary>
sealed record PickedFile(string Name, string ContentType, byte[] Data);

enum ShareOutcome
{
    Shared,
    Cancelled,
    /// <summary>The browser has no Web Share API, or cannot share this kind of content.</summary>
    Unsupported,
    Failed,
}

/// <summary>What the browser says about itself, the screen and the network at one moment.</summary>
sealed record BrowserSnapshot
{
    public string UserAgent { get; init; } = "";
    public string Vendor { get; init; } = "";
    /// <summary>The operating system as User-Agent Client Hints name it ("Windows", "Android"), when available.</summary>
    public string Platform { get; init; } = "";
    public bool Mobile { get; init; }
    public IReadOnlyList<(string Brand, string Version)> Brands { get; init; } = [];
    public string Language { get; init; } = "";
    public bool Online { get; init; } = true;
    public string ConnectionType { get; init; } = "";
    public double ScreenWidth { get; init; }
    public double ScreenHeight { get; init; }
    public double Density { get; init; } = 1;
    public string Orientation { get; init; } = "";
    public double Angle { get; init; }
    public bool Dark { get; init; }
    public bool CoarsePointer { get; init; }
    public bool Automated { get; init; }
    public string Direction { get; init; } = "ltr";
    public string Href { get; init; } = "";
    public string Title { get; init; } = "";

    public static BrowserSnapshot Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        string Text(string name) => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";
        bool Flag(string name, bool fallback = false) => root.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False ? value.GetBoolean() : fallback;
        double Number(string name, double fallback = 0) => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : fallback;

        var brands = new List<(string, string)>();
        if (root.TryGetProperty("brands", out var list) && list.ValueKind == JsonValueKind.Array)
        {
            foreach (var brand in list.EnumerateArray())
            {
                if (brand.ValueKind != JsonValueKind.Object)
                    continue;
                var name = brand.TryGetProperty("brand", out var b) ? b.GetString() ?? "" : "";
                var version = brand.TryGetProperty("version", out var v) ? v.GetString() ?? "" : "";
                brands.Add((name, version));
            }
        }

        return new BrowserSnapshot
        {
            UserAgent = Text("userAgent"),
            Vendor = Text("vendor"),
            Platform = Text("platform"),
            Mobile = Flag("mobile"),
            Brands = brands,
            Language = Text("language"),
            Online = Flag("online", true),
            ConnectionType = Text("connection"),
            ScreenWidth = Number("screenWidth"),
            ScreenHeight = Number("screenHeight"),
            Density = Number("density", 1) is > 0 and var density ? density : 1,
            Orientation = Text("orientation"),
            Angle = Number("angle"),
            Dark = Flag("dark"),
            CoarsePointer = Flag("coarsePointer"),
            Automated = Flag("webdriver"),
            Direction = Text("direction") is { Length: > 0 } direction ? direction : "ltr",
            Href = Text("href"),
            Title = Text("title"),
        };
    }
}
