using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.ApplicationModel.Communication;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Devices;
using Microsoft.Maui.Networking;
using Microsoft.Maui.Storage;
using Relay.Core;

namespace Relay.Maui;

// Plain .NET MAUI Essentials: the same code runs on Android, iOS, Windows and, through Ooui.Maui.Essentials, in the
// browser. Nothing here knows about Ooui.

/// <summary>Clipboard, Share, FilePicker, Email and PhoneDialer for the view models.</summary>
public sealed class MauiDeviceServices : IDeviceServices
{
    public Task CopyAsync(string text) => Clipboard.Default.SetTextAsync(text);

    public Task ShareAsync(string title, string text, string? link) =>
        Share.Default.RequestAsync(new ShareTextRequest { Title = title, Text = text, Uri = link });

    public async Task<Attachment?> PickAttachmentAsync()
    {
        // Called first thing in the command: browsers open the file dialog only in reply to the click.
        var file = await FilePicker.Default.PickAsync();
        if (file is null)
            return null;
        // Every platform hands over a file on disk (a cache copy on Android and iOS), so its size is at hand.
        var size = File.Exists(file.FullPath) ? new FileInfo(file.FullPath).Length : 0;
        return new Attachment(file.FileName, file.ContentType, size);
    }

    public Task EmailAsync(string address, string subject) =>
        Email.Default.ComposeAsync(new EmailMessage(subject, string.Empty, address));

    public void Call(string phoneNumber) => PhoneDialer.Default.Open(phoneNumber);
}

/// <summary>Connectivity, for the inbox's offline banner.</summary>
public sealed class MauiNetworkStatus : INetworkStatus
{
    public MauiNetworkStatus()
    {
        try
        {
            Connectivity.Current.ConnectivityChanged += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
        }
        catch (NotImplementedException)
        {
            // A host without Essentials (unit tests): always online.
        }
    }

    public bool IsOnline
    {
        get
        {
            try
            {
                return Connectivity.Current.NetworkAccess != NetworkAccess.None;
            }
            catch (NotImplementedException)
            {
                return true;
            }
        }
    }

    public event EventHandler? Changed;
}

/// <summary>AppInfo, DeviceInfo and DeviceDisplay, for the "This device" card in Settings.</summary>
public sealed class MauiAppEnvironment : IAppEnvironment
{
    public IReadOnlyList<EnvironmentDetail> Details
    {
        get
        {
            var details = new List<EnvironmentDetail>();
            void Add(string label, Func<string> value)
            {
                try
                {
                    details.Add(new EnvironmentDetail(label, value()));
                }
                catch (NotImplementedException)
                {
                    // Not available on this host.
                }
            }
            Add("App", () => $"{AppInfo.Current.Name} {AppInfo.Current.VersionString}");
            Add("Device", () => DeviceInfo.Current.Name);
            Add("Platform", () => $"{DeviceInfo.Current.Platform} · {DeviceInfo.Current.Idiom} · {DeviceInfo.Current.Model}");
            Add("Display", () =>
            {
                var display = DeviceDisplay.Current.MainDisplayInfo;
                return $"{display.Width:0} × {display.Height:0} px at {display.Density:0.##}x, {display.Orientation}";
            });
            Add("System theme", () => AppInfo.Current.RequestedTheme.ToString());
            return details;
        }
    }
}

/// <summary>Preferences, so saved settings come back after a restart (or a reload in the browser).</summary>
public sealed class PreferencesKeyValueStore : IKeyValueStore
{
    readonly MemoryKeyValueStore fallback = new();

    public string? Get(string key)
    {
        try
        {
            return Preferences.Default.Get<string?>(key, null);
        }
        catch (NotImplementedException)
        {
            return fallback.Get(key);
        }
    }

    public void Set(string key, string value)
    {
        try
        {
            Preferences.Default.Set(key, value);
        }
        catch (NotImplementedException)
        {
            fallback.Set(key, value);
        }
    }
}
