using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.Maui.Devices;

namespace Ooui.Maui;

/// <summary>
/// A plain <see cref="IDeviceInfo"/> for apps without Ooui.Maui.Essentials. MAUI's non-platform build throws from
/// every DeviceInfo member, and parts of Controls ask it anyway (FlyoutPage asks for the idiom, OnPlatform and
/// OnIdiom for platform and idiom). This one says "a desktop browser"; Ooui.Maui.Essentials replaces it with what
/// the browser reports.
/// </summary>
sealed class OouiDeviceFallback : IDeviceInfo
{
    public static DevicePlatform Browser { get; } = DevicePlatform.Create("Browser");

    public string Model => "Browser";
    public string Manufacturer => "";
    public string Name => "Browser";
    public string VersionString => "1.0";
    public Version Version => new(1, 0);
    public DevicePlatform Platform => Browser;
    public DeviceIdiom Idiom => DeviceIdiom.Desktop;
    public DeviceType DeviceType => DeviceType.Unknown;

    /// <summary>Installs the fallback unless DeviceInfo already works (a platform build, or Essentials).</summary>
    [DynamicDependency(DynamicallyAccessedMemberTypes.NonPublicMethods, typeof(DeviceInfo))]
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "SetCurrent is kept by DynamicDependency.")]
    public static void InstallIfMissing()
    {
        try
        {
            _ = DeviceInfo.Current.Idiom;
            return;
        }
        catch (NotImplementedException)
        {
        }
        typeof(DeviceInfo).GetMethod("SetCurrent", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
            ?.Invoke(null, [new OouiDeviceFallback()]);
    }
}
