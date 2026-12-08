using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.Maui.Media;
using Microsoft.Maui.Storage;

namespace Ooui.Maui.Essentials;

/// <summary>
/// <see cref="IFilePicker"/> with the browser's file dialog. Browsers open it only in reply to a click or a
/// key press, so call PickAsync straight from a command or a Clicked handler, before any other await.
/// </summary>
sealed class BrowserFilePicker(IBrowserHost host) : IFilePicker
{
    public async Task<FileResult?> PickAsync(PickOptions? options = null) =>
        (await PickAsync(options, multiple: false)).FirstOrDefault();

    public async Task<IEnumerable<FileResult>?> PickMultipleAsync(PickOptions? options = null) =>
        await PickAsync(options, multiple: true);

    async Task<IReadOnlyList<FileResult>> PickAsync(PickOptions? options, bool multiple)
    {
        var files = await host.PickFilesAsync(Accept(options), multiple, capture: null);
        return files.Select(BrowserFiles.Save).ToArray();
    }

    /// <summary>
    /// The input's accept attribute: the types of <see cref="BrowserPickOptions"/>, or those of
    /// <see cref="PickOptions.FileTypes"/> where MAUI lets them be created.
    /// </summary>
    internal static string Accept(PickOptions? options)
    {
        if (options is BrowserPickOptions browser)
            return Join(browser.BrowserFileTypes);
        return Accept(options?.FileTypes);
    }

    /// <summary>
    /// A file type can list values for <see cref="OouiDevicePlatform.Browser"/>; without them the browser
    /// understands the extensions (WinUI, ".pdf") and MIME types (Android, "application/pdf") listed for the other
    /// platforms, so those are used.
    /// </summary>
    internal static string Accept(FilePickerFileType? types)
    {
        if (types is null)
            return "";
        IEnumerable<string>? values = null;
        try
        {
            values = types.Value;
        }
        catch (Exception error) when (error is PlatformNotSupportedException or TypeInitializationException)
        {
            // No values for the browser, or the class could not set up its predefined types (they throw in MAUI's
            // non-platform build). The instance itself is fine: its dictionary is read directly.
        }
        values ??= AllPlatformValues(types);
        return Join(values);
    }

    internal static string Join(IEnumerable<string> values)
    {
        var tokens = new List<string>();
        foreach (var raw in values)
        {
            var token = raw?.Trim() ?? "";
            if (token.Length == 0)
                continue;
            if (!token.StartsWith('.') && !token.Contains('/'))
            {
                // A bare extension ("pdf") is fine; dotted names ("public.image", "com.adobe.pdf") are Apple types.
                if (!token.All(char.IsLetterOrDigit))
                    continue;
                token = "." + token;
            }
            if (!tokens.Contains(token, StringComparer.OrdinalIgnoreCase))
                tokens.Add(token);
        }
        return string.Join(",", tokens);
    }

    [DynamicDependency(DynamicallyAccessedMemberTypes.NonPublicFields, typeof(FilePickerFileType))]
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "The field is kept by DynamicDependency.")]
    static IEnumerable<string> AllPlatformValues(FilePickerFileType types)
    {
        var field = typeof(FilePickerFileType).GetField("fileTypes", BindingFlags.Instance | BindingFlags.NonPublic);
        return field?.GetValue(types) is IDictionary<Microsoft.Maui.Devices.DevicePlatform, IEnumerable<string>> all
            ? all.Values.SelectMany(list => list ?? [])
            : [];
    }
}

/// <summary>
/// Pick options with the file types for the browser's file dialog: extensions (".pdf") and MIME types
/// ("application/pdf", "image/*"). A <see cref="FilePickerFileType"/> of your own works as well, but MAUI's
/// predefined ones (<see cref="FilePickerFileType.Images"/>, <see cref="PickOptions.Images"/>) throw outside its
/// platform builds. These options say exactly what the browser gets:
/// <code>
/// var options = OperatingSystem.IsBrowser()
///     ? new BrowserPickOptions(".pdf", "image/*")
///     : new PickOptions { FileTypes = myFileTypes };
/// </code>
/// </summary>
public class BrowserPickOptions : PickOptions
{
    public BrowserPickOptions(params string[] browserFileTypes) =>
        BrowserFileTypes = browserFileTypes.ToList();

    /// <summary>Extensions and MIME types the dialog offers; empty means any file.</summary>
    public IList<string> BrowserFileTypes { get; }
}

/// <summary>
/// <see cref="IMediaPicker"/> with the browser's file dialog, limited to images or videos. Capture adds the
/// capture attribute: phones open the camera, desktop browsers show the normal file dialog. Size and
/// quality options are not applied; the file comes as the user picked it.
/// </summary>
sealed class BrowserMediaPicker(IBrowserHost host) : IMediaPicker
{
    public bool IsCaptureSupported => host.Snapshot.CoarsePointer || host.Snapshot.Mobile;

    [Obsolete("Switch to PickPhotosAsync which also allows multiple selections.")]
    public async Task<FileResult?> PickPhotoAsync(MediaPickerOptions? options = null) =>
        (await PickAsync("image/*", 1, null)).FirstOrDefault();

    public Task<List<FileResult>> PickPhotosAsync(MediaPickerOptions? options = null) =>
        PickAsync("image/*", options?.SelectionLimit ?? 1, null);

    public async Task<FileResult?> CapturePhotoAsync(MediaPickerOptions? options = null) =>
        (await PickAsync("image/*", 1, "environment")).FirstOrDefault();

    [Obsolete("Switch to PickVideosAsync which also allows multiple selections.")]
    public async Task<FileResult?> PickVideoAsync(MediaPickerOptions? options = null) =>
        (await PickAsync("video/*", 1, null)).FirstOrDefault();

    public Task<List<FileResult>> PickVideosAsync(MediaPickerOptions? options = null) =>
        PickAsync("video/*", options?.SelectionLimit ?? 1, null);

    public async Task<FileResult?> CaptureVideoAsync(MediaPickerOptions? options = null) =>
        (await PickAsync("video/*", 1, "environment")).FirstOrDefault();

    async Task<List<FileResult>> PickAsync(string accept, int limit, string? capture)
    {
        // SelectionLimit 0 means no limit, 1 a single file.
        var files = await host.PickFilesAsync(accept, multiple: limit != 1, capture);
        var picked = limit > 0 ? files.Take(limit) : files;
        return picked.Select(BrowserFiles.Save).ToList();
    }
}
