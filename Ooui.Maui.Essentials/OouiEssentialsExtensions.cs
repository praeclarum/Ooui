using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Maui;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.ApplicationModel.Communication;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Devices;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.Media;
using Microsoft.Maui.Networking;
using Microsoft.Maui.Storage;

namespace Ooui.Maui.Essentials;

/// <summary>Turns on .NET MAUI Essentials for an Ooui.Maui app that runs in the browser (WebAssembly).</summary>
public static class OouiEssentialsExtensions
{
    /// <summary>
    /// Makes FilePicker, MediaPicker, Preferences, Clipboard, Launcher, Browser, Share, Email, Sms, PhoneDialer,
    /// Connectivity, DeviceInfo, DeviceDisplay, AppInfo and FileSystem work in the browser: both their static
    /// entry points (<c>FilePicker.Default</c>, <c>Preferences.Get</c>, …) and the interfaces in the service
    /// collection (<see cref="IFilePicker"/>, …). The app theme then follows the browser's light or dark setting.
    /// Outside a browser (tests, an Ooui server) it changes nothing.
    /// </summary>
    public static MauiAppBuilder UseOouiEssentials(this MauiAppBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        if (!OperatingSystem.IsBrowser())
            return builder;
        return builder.UseOouiEssentials(new JsBrowserHost());
    }

    internal static MauiAppBuilder UseOouiEssentials(this MauiAppBuilder builder, IBrowserHost host)
    {
        var essentials = BrowserEssentials.Install(host, Assembly.GetEntryAssembly());
        var services = builder.Services;
        services.Replace(ServiceDescriptor.Singleton<IFilePicker>(essentials.FilePicker));
        services.Replace(ServiceDescriptor.Singleton<IMediaPicker>(essentials.MediaPicker));
        services.Replace(ServiceDescriptor.Singleton<IPreferences>(essentials.Preferences));
        services.Replace(ServiceDescriptor.Singleton<IClipboard>(essentials.Clipboard));
        services.Replace(ServiceDescriptor.Singleton<ILauncher>(essentials.Launcher));
        services.Replace(ServiceDescriptor.Singleton<IBrowser>(essentials.Browser));
        services.Replace(ServiceDescriptor.Singleton<IShare>(essentials.Share));
        services.Replace(ServiceDescriptor.Singleton<IEmail>(essentials.Email));
        services.Replace(ServiceDescriptor.Singleton<ISms>(essentials.Sms));
        services.Replace(ServiceDescriptor.Singleton<IPhoneDialer>(essentials.PhoneDialer));
        services.Replace(ServiceDescriptor.Singleton<IConnectivity>(essentials.Connectivity));
        services.Replace(ServiceDescriptor.Singleton<IDeviceInfo>(essentials.DeviceInfo));
        services.Replace(ServiceDescriptor.Singleton<IDeviceDisplay>(essentials.DeviceDisplay));
        services.Replace(ServiceDescriptor.Singleton<IAppInfo>(essentials.AppInfo));
        services.Replace(ServiceDescriptor.Singleton<IFileSystem>(essentials.FileSystem));
        return builder;
    }
}

/// <summary>The browser implementations of one app, and their installation as MAUI's defaults.</summary>
sealed class BrowserEssentials
{
    BrowserEssentials(IBrowserHost host, Assembly? entry)
    {
        var appName = entry?.GetName().Name ?? "app";
        FilePicker = new BrowserFilePicker(host);
        MediaPicker = new BrowserMediaPicker(host);
        Preferences = new BrowserPreferences(host, appName);
        Clipboard = new BrowserClipboard(host);
        Launcher = new BrowserLauncher(host);
        Browser = new BrowserBrowser(host);
        Share = new BrowserShare(host, Clipboard);
        Email = new BrowserEmail(host);
        Sms = new BrowserSms(host);
        PhoneDialer = new BrowserPhoneDialer(host);
        Connectivity = new BrowserConnectivity(host);
        DeviceInfo = new BrowserDeviceInfo(host);
        DeviceDisplay = new BrowserDeviceDisplay(host);
        AppInfo = new BrowserAppInfo(host, entry);
        FileSystem = new BrowserFileSystem(host, appName);
        lastDark = host.Snapshot.Dark;
        host.SnapshotChanged += OnSnapshotChanged;
    }

    public BrowserFilePicker FilePicker { get; }
    public BrowserMediaPicker MediaPicker { get; }
    public BrowserPreferences Preferences { get; }
    public BrowserClipboard Clipboard { get; }
    public BrowserLauncher Launcher { get; }
    public BrowserBrowser Browser { get; }
    public BrowserShare Share { get; }
    public BrowserEmail Email { get; }
    public BrowserSms Sms { get; }
    public BrowserPhoneDialer PhoneDialer { get; }
    public BrowserConnectivity Connectivity { get; }
    public BrowserDeviceInfo DeviceInfo { get; }
    public BrowserDeviceDisplay DeviceDisplay { get; }
    public BrowserAppInfo AppInfo { get; }
    public BrowserFileSystem FileSystem { get; }

    bool lastDark;

    // The platforms call IApplication.ThemeChanged when the system switches between light and dark; the
    // browser's prefers-color-scheme is that switch here. Application then reads AppInfo.RequestedTheme again.
    void OnSnapshotChanged(object? sender, BrowserSnapshot snapshot)
    {
        if (snapshot.Dark == lastDark)
            return;
        lastDark = snapshot.Dark;
        (Application.Current as IApplication)?.ThemeChanged();
    }

    /// <summary>
    /// MAUI keeps the static entry points' implementations in fields that only its platform builds set, through
    /// internal SetDefault and SetCurrent methods. They are set the same way here.
    /// </summary>
    [DynamicDependency(DynamicallyAccessedMemberTypes.NonPublicMethods, typeof(Microsoft.Maui.Storage.FilePicker))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.NonPublicMethods, typeof(Microsoft.Maui.Media.MediaPicker))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.NonPublicMethods, typeof(Microsoft.Maui.Storage.Preferences))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.NonPublicMethods, typeof(Microsoft.Maui.ApplicationModel.DataTransfer.Clipboard))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.NonPublicMethods, typeof(Microsoft.Maui.ApplicationModel.Launcher))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.NonPublicMethods, typeof(Microsoft.Maui.ApplicationModel.Browser))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.NonPublicMethods, typeof(Microsoft.Maui.ApplicationModel.DataTransfer.Share))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.NonPublicMethods, typeof(Microsoft.Maui.ApplicationModel.Communication.Email))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.NonPublicMethods, typeof(Microsoft.Maui.ApplicationModel.Communication.Sms))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.NonPublicMethods, typeof(Microsoft.Maui.ApplicationModel.Communication.PhoneDialer))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.NonPublicMethods, typeof(Microsoft.Maui.Networking.Connectivity))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.NonPublicMethods, typeof(Microsoft.Maui.Devices.DeviceInfo))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.NonPublicMethods, typeof(Microsoft.Maui.Devices.DeviceDisplay))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.NonPublicMethods, typeof(Microsoft.Maui.ApplicationModel.AppInfo))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.NonPublicMethods, typeof(Microsoft.Maui.Storage.FileSystem))]
    public static BrowserEssentials Install(IBrowserHost host, Assembly? entry)
    {
        var essentials = new BrowserEssentials(host, entry);
        Set(typeof(Microsoft.Maui.Storage.FilePicker), "SetDefault", essentials.FilePicker);
        Set(typeof(Microsoft.Maui.Media.MediaPicker), "SetDefault", essentials.MediaPicker);
        Set(typeof(Microsoft.Maui.Storage.Preferences), "SetDefault", essentials.Preferences);
        Set(typeof(Microsoft.Maui.ApplicationModel.DataTransfer.Clipboard), "SetDefault", essentials.Clipboard);
        Set(typeof(Microsoft.Maui.ApplicationModel.Launcher), "SetDefault", essentials.Launcher);
        Set(typeof(Microsoft.Maui.ApplicationModel.Browser), "SetDefault", essentials.Browser);
        Set(typeof(Microsoft.Maui.ApplicationModel.DataTransfer.Share), "SetDefault", essentials.Share);
        Set(typeof(Microsoft.Maui.ApplicationModel.Communication.Email), "SetDefault", essentials.Email);
        Set(typeof(Microsoft.Maui.ApplicationModel.Communication.Sms), "SetDefault", essentials.Sms);
        Set(typeof(Microsoft.Maui.ApplicationModel.Communication.PhoneDialer), "SetDefault", essentials.PhoneDialer);
        Set(typeof(Microsoft.Maui.Networking.Connectivity), "SetCurrent", essentials.Connectivity);
        Set(typeof(Microsoft.Maui.Devices.DeviceInfo), "SetCurrent", essentials.DeviceInfo);
        Set(typeof(Microsoft.Maui.Devices.DeviceDisplay), "SetCurrent", essentials.DeviceDisplay);
        Set(typeof(Microsoft.Maui.ApplicationModel.AppInfo), "SetCurrent", essentials.AppInfo);
        Set(typeof(Microsoft.Maui.Storage.FileSystem), "SetCurrent", essentials.FileSystem);
        return essentials;
    }

    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "The methods are kept by DynamicDependency on Install.")]
    static void Set(Type entryPoint, string method, object implementation)
    {
        var setter = entryPoint.GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
            ?? throw new InvalidOperationException($"{entryPoint.FullName}.{method} was not found. This version of .NET MAUI is not supported by Ooui.Maui.Essentials.");
        setter.Invoke(null, [implementation]);
    }
}
