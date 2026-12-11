using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Devices;
using Microsoft.Maui.Networking;
using Microsoft.Maui.Storage;

namespace Ooui.Maui.Essentials;

/// <summary>The <see cref="DevicePlatform"/> that <see cref="DeviceInfo.Platform"/> reports in the browser.</summary>
public static class OouiDevicePlatform
{
    /// <summary>
    /// "Browser". <c>OnPlatform</c> falls back to its Default here; a <see cref="Microsoft.Maui.Storage.FilePickerFileType"/>
    /// can list browser file types (extensions and MIME types) under this key.
    /// </summary>
    public static DevicePlatform Browser { get; } = DevicePlatform.Create("Browser");
}

/// <summary>
/// <see cref="IDeviceInfo"/> from the browser: Model is the operating system, Manufacturer the browser's maker,
/// Name "Chrome on Windows", the version the browser's. The idiom comes from the system first (a desktop system
/// is a desktop, as in MAUI on Windows and macOS; a mobile browser is a phone or, with a screen of 600 points or
/// more, a tablet; iPadOS is a tablet), then from the pointer and the screen.
/// </summary>
sealed partial class BrowserDeviceInfo(IBrowserHost host) : IDeviceInfo
{
    BrowserSnapshot Snapshot => host.Snapshot;

    public string Model => OperatingSystemName(Snapshot);

    public string Manufacturer => BrowserName(Snapshot) switch
    {
        "Chrome" => "Google",
        "Edge" => "Microsoft",
        "Firefox" => "Mozilla",
        "Safari" => "Apple",
        "Opera" => "Opera",
        "Samsung Internet" => "Samsung",
        var other => string.IsNullOrEmpty(Snapshot.Vendor) ? other : Snapshot.Vendor,
    };

    public string Name => $"{BrowserName(Snapshot)} on {OperatingSystemName(Snapshot)}";

    public string VersionString => BrowserVersion(Snapshot);

    public Version Version => ParseVersion(VersionString);

    public DevicePlatform Platform => OouiDevicePlatform.Browser;

    public DeviceIdiom Idiom => IdiomOf(Snapshot);

    public DeviceType DeviceType => Snapshot.Automated ? DeviceType.Virtual : DeviceType.Physical;

    internal static DeviceIdiom IdiomOf(BrowserSnapshot snapshot)
    {
        var shortSide = Math.Min(snapshot.ScreenWidth, snapshot.ScreenHeight);
        var small = shortSide > 0 && shortSide < 600;
        var system = OperatingSystemName(snapshot);
        var agent = snapshot.UserAgent;
        // iPadOS asks for desktop pages and says "Macintosh"; only its touch screen gives it away.
        if (agent.Contains("iPad", StringComparison.Ordinal) || (system == "macOS" && snapshot.CoarsePointer))
            return DeviceIdiom.Tablet;
        if (snapshot.Mobile || agent.Contains("Mobi", StringComparison.Ordinal))
            return small || shortSide <= 0 ? DeviceIdiom.Phone : DeviceIdiom.Tablet;
        if (system is "Android" or "iOS")
            return small ? DeviceIdiom.Phone : DeviceIdiom.Tablet;
        // A desktop system is a desktop, touch screen or not, as MAUI reports it on Windows and macOS.
        if (system is "Windows" or "macOS" or "Linux" or "Chrome OS")
            return DeviceIdiom.Desktop;
        if (!snapshot.CoarsePointer)
            return DeviceIdiom.Desktop;
        return small ? DeviceIdiom.Phone : DeviceIdiom.Tablet;
    }

    internal static string BrowserName(BrowserSnapshot snapshot) => Browser(snapshot).Name;

    internal static string BrowserVersion(BrowserSnapshot snapshot) => Browser(snapshot).Version;

    static (string Name, string Version) Browser(BrowserSnapshot snapshot)
    {
        // Client Hints name the browser directly; skip the placeholder brands and the shared Chromium engine.
        foreach (var (brand, version) in snapshot.Brands)
        {
            var name = brand switch
            {
                "Google Chrome" => "Chrome",
                "Microsoft Edge" => "Edge",
                "Opera" => "Opera",
                "Samsung Internet" => "Samsung Internet",
                _ => null,
            };
            if (name is not null)
                return (name, version);
        }

        var agent = snapshot.UserAgent;
        foreach (var (pattern, name) in new[]
        {
            (EdgeAgent(), "Edge"), (OperaAgent(), "Opera"), (SamsungAgent(), "Samsung Internet"),
            (FirefoxAgent(), "Firefox"), (ChromeAgent(), "Chrome"), (SafariAgent(), "Safari"),
        })
        {
            var match = pattern.Match(agent);
            if (match.Success)
                return (name, match.Groups[1].Value);
        }

        foreach (var (brand, version) in snapshot.Brands)
        {
            if (brand == "Chromium")
                return ("Chromium", version);
        }
        return ("Browser", "");
    }

    internal static string OperatingSystemName(BrowserSnapshot snapshot)
    {
        if (!string.IsNullOrEmpty(snapshot.Platform) && snapshot.Platform != "Unknown")
            return snapshot.Platform;
        var agent = snapshot.UserAgent;
        if (agent.Contains("Android", StringComparison.Ordinal)) return "Android";
        if (agent.Contains("iPhone", StringComparison.Ordinal) || agent.Contains("iPad", StringComparison.Ordinal)) return "iOS";
        if (agent.Contains("Windows", StringComparison.Ordinal)) return "Windows";
        if (agent.Contains("CrOS", StringComparison.Ordinal)) return "Chrome OS";
        if (agent.Contains("Mac OS X", StringComparison.Ordinal) || agent.Contains("Macintosh", StringComparison.Ordinal)) return "macOS";
        if (agent.Contains("Linux", StringComparison.Ordinal)) return "Linux";
        return "Unknown";
    }

    internal static Version ParseVersion(string text)
    {
        var parts = text.Split('.', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => int.TryParse(part, out var number) ? number : 0)
            .Take(4)
            .ToList();
        while (parts.Count < 2)
            parts.Add(0);
        return parts.Count switch
        {
            2 => new Version(parts[0], parts[1]),
            3 => new Version(parts[0], parts[1], parts[2]),
            _ => new Version(parts[0], parts[1], parts[2], parts[3]),
        };
    }

    [GeneratedRegex(@"Edg(?:e|A|iOS)?/([\d.]+)")] private static partial Regex EdgeAgent();
    [GeneratedRegex(@"(?:OPR|Opera)/([\d.]+)")] private static partial Regex OperaAgent();
    [GeneratedRegex(@"SamsungBrowser/([\d.]+)")] private static partial Regex SamsungAgent();
    [GeneratedRegex(@"(?:Firefox|FxiOS)/([\d.]+)")] private static partial Regex FirefoxAgent();
    [GeneratedRegex(@"(?:Chrome|CriOS)/([\d.]+)")] private static partial Regex ChromeAgent();
    [GeneratedRegex(@"Version/([\d.]+).*Safari/")] private static partial Regex SafariAgent();
}

/// <summary>
/// <see cref="IDeviceDisplay"/> from <c>screen</c>: the size in physical pixels (CSS pixels times
/// devicePixelRatio), the orientation from screen.orientation. KeepScreenOn uses the Screen Wake Lock API.
/// </summary>
sealed class BrowserDeviceDisplay : IDeviceDisplay
{
    readonly IBrowserHost host;
    DisplayInfo current;
    bool keepScreenOn;

    public BrowserDeviceDisplay(IBrowserHost host)
    {
        this.host = host;
        current = InfoOf(host.Snapshot);
        host.SnapshotChanged += OnSnapshotChanged;
    }

    public bool KeepScreenOn
    {
        get => keepScreenOn;
        set
        {
            if (keepScreenOn == value)
                return;
            keepScreenOn = value;
            _ = host.SetWakeLockAsync(value);
        }
    }

    public DisplayInfo MainDisplayInfo => current;

    public event EventHandler<DisplayInfoChangedEventArgs>? MainDisplayInfoChanged;

    void OnSnapshotChanged(object? sender, BrowserSnapshot snapshot)
    {
        var next = InfoOf(snapshot);
        if (next.Equals(current))
            return;
        current = next;
        MainDisplayInfoChanged?.Invoke(this, new DisplayInfoChangedEventArgs(next));
    }

    internal static DisplayInfo InfoOf(BrowserSnapshot snapshot)
    {
        var density = snapshot.Density;
        var orientation = snapshot.Orientation switch
        {
            var type when type.StartsWith("portrait", StringComparison.Ordinal) => DisplayOrientation.Portrait,
            var type when type.StartsWith("landscape", StringComparison.Ordinal) => DisplayOrientation.Landscape,
            _ when snapshot.ScreenWidth <= 0 || snapshot.ScreenHeight <= 0 => DisplayOrientation.Unknown,
            _ => snapshot.ScreenWidth >= snapshot.ScreenHeight ? DisplayOrientation.Landscape : DisplayOrientation.Portrait,
        };
        var angle = ((int)Math.Round(snapshot.Angle) % 360 + 360) % 360;
        var rotation = angle switch
        {
            90 => DisplayRotation.Rotation90,
            180 => DisplayRotation.Rotation180,
            270 => DisplayRotation.Rotation270,
            _ => DisplayRotation.Rotation0,
        };
        return new DisplayInfo(snapshot.ScreenWidth * density, snapshot.ScreenHeight * density, density, orientation, rotation);
    }
}

/// <summary>
/// <see cref="IConnectivity"/> from navigator.onLine and, where a browser has it, the Network Information API.
/// Online means the device has a network; browsers cannot tell whether that network reaches the internet.
/// </summary>
sealed class BrowserConnectivity : IConnectivity
{
    readonly IBrowserHost host;
    NetworkAccess access;
    ConnectionProfile[] profiles;

    public BrowserConnectivity(IBrowserHost host)
    {
        this.host = host;
        (access, profiles) = StateOf(host.Snapshot);
        host.SnapshotChanged += OnSnapshotChanged;
    }

    public IEnumerable<ConnectionProfile> ConnectionProfiles => profiles;

    public NetworkAccess NetworkAccess => access;

    public event EventHandler<ConnectivityChangedEventArgs>? ConnectivityChanged;

    void OnSnapshotChanged(object? sender, BrowserSnapshot snapshot)
    {
        var (nextAccess, nextProfiles) = StateOf(snapshot);
        if (nextAccess == access && nextProfiles.SequenceEqual(profiles))
            return;
        access = nextAccess;
        profiles = nextProfiles;
        ConnectivityChanged?.Invoke(this, new ConnectivityChangedEventArgs(access, profiles));
    }

    internal static (NetworkAccess, ConnectionProfile[]) StateOf(BrowserSnapshot snapshot)
    {
        if (!snapshot.Online)
            return (NetworkAccess.None, []);
        var profile = snapshot.ConnectionType switch
        {
            "wifi" => ConnectionProfile.WiFi,
            "cellular" or "wimax" => ConnectionProfile.Cellular,
            "ethernet" => ConnectionProfile.Ethernet,
            "bluetooth" => ConnectionProfile.Bluetooth,
            _ => ConnectionProfile.Unknown,
        };
        return (NetworkAccess.Internet, [profile]);
    }
}

/// <summary>
/// <see cref="IAppInfo"/>: name and version come from the app's entry assembly (the name from the page title
/// when it has one), the theme from prefers-color-scheme, the layout direction from the page.
/// </summary>
sealed class BrowserAppInfo(IBrowserHost host, Assembly? entry) : IAppInfo
{
    readonly AssemblyName? assemblyName = entry?.GetName();

    public string PackageName => assemblyName?.Name ?? "app";

    public string Name => !string.IsNullOrWhiteSpace(host.Snapshot.Title) ? host.Snapshot.Title : PackageName;

    public string VersionString
    {
        get
        {
            var informational = entry?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (!string.IsNullOrEmpty(informational))
                return informational.Split('+')[0];
            return Version.ToString(3);
        }
    }

    public Version Version => assemblyName?.Version ?? new Version(1, 0, 0, 0);

    public string BuildString => Version.Build.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>A web page cannot open the browser's or the system's settings, so this does nothing.</summary>
    public void ShowSettingsUI()
    {
    }

    public AppTheme RequestedTheme => host.Snapshot.Dark ? AppTheme.Dark : AppTheme.Light;

    public AppPackagingModel PackagingModel => AppPackagingModel.Unpackaged;

    public LayoutDirection RequestedLayoutDirection =>
        host.Snapshot.Direction == "rtl" ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight;
}

/// <summary>
/// <see cref="IFileSystem"/>: the cache and app data folders are in the app's in-memory file system, so they
/// are empty again after a reload (use Preferences for what must last). App package files are fetched from
/// the site, relative to the page: put them in wwwroot.
/// </summary>
sealed class BrowserFileSystem(IBrowserHost host, string appName) : IFileSystem
{
    public string CacheDirectory => Ensure(Path.Combine(Path.GetTempPath(), "ooui-cache", appName));

    public string AppDataDirectory => Ensure(Path.Combine(Path.GetTempPath(), "ooui-data", appName));

    public async Task<Stream> OpenAppPackageFileAsync(string filename)
    {
        ArgumentNullException.ThrowIfNull(filename);
        var data = await host.FetchAsync(PackagePath(filename))
            ?? throw new FileNotFoundException($"The site has no file '{filename}' next to the page.", filename);
        return new MemoryStream(data, writable: false);
    }

    public async Task<bool> AppPackageFileExistsAsync(string filename)
    {
        ArgumentNullException.ThrowIfNull(filename);
        return await host.FetchAsync(PackagePath(filename)) is not null;
    }

    static string PackagePath(string filename) =>
        string.Join("/", filename.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.EscapeDataString));

    static string Ensure(string directory)
    {
        Directory.CreateDirectory(directory);
        return directory;
    }
}
