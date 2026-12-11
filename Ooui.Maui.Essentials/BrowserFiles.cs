using Microsoft.Maui.Storage;

namespace Ooui.Maui.Essentials;

/// <summary>
/// Picked files live in the app's in-memory file system: the browser hands over their bytes, and a
/// <see cref="FileResult"/> needs a path. They are gone when the page is closed or reloaded.
/// </summary>
static class BrowserFiles
{
    public static string PickedDirectory => Path.Combine(Path.GetTempPath(), "ooui-picked");

    public static FileResult Save(PickedFile file)
    {
        var directory = Path.Combine(PickedDirectory, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, SafeName(file.Name));
        File.WriteAllBytes(path, file.Data);
        // An explicit content type: working it out from the extension is one of the MAUI parts that throws here.
        return new FileResult(path, ContentType(file.ContentType, path));
    }

    public static string SafeName(string name)
    {
        var fileName = Path.GetFileName(name.Replace('\\', '/'));
        foreach (var invalid in Path.GetInvalidFileNameChars())
            fileName = fileName.Replace(invalid, '_');
        return string.IsNullOrWhiteSpace(fileName) ? "file" : fileName;
    }

    public static string ContentType(string? reported, string path)
    {
        if (!string.IsNullOrWhiteSpace(reported))
            return reported;
        return Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".txt" => "text/plain",
            ".csv" => "text/csv",
            ".md" => "text/markdown",
            ".html" or ".htm" => "text/html",
            ".json" => "application/json",
            ".xml" => "application/xml",
            ".pdf" => "application/pdf",
            ".zip" => "application/zip",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            ".svg" => "image/svg+xml",
            ".heic" => "image/heic",
            ".mp4" => "video/mp4",
            ".webm" => "video/webm",
            ".mov" => "video/quicktime",
            ".mp3" => "audio/mpeg",
            ".wav" => "audio/wav",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            ".pptx" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
            _ => "application/octet-stream",
        };
    }

    /// <summary>The bytes of a file the app hands to Share or Launcher, read from its path.</summary>
    public static PickedFile Load(FileBase file)
    {
        var path = file.FullPath;
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            throw new FileNotFoundException("The browser can only share or open files that exist in the app's file system.", path);
        return new PickedFile(file.FileName, ContentType(SafeContentType(file), path), File.ReadAllBytes(path));
    }

    static string? SafeContentType(FileBase file)
    {
        try
        {
            return file.ContentType;
        }
        catch (Exception error) when (error is NotImplementedException or NotSupportedException or PlatformNotSupportedException)
        {
            // A file made without a content type asks the platform for one, which MAUI does not have here.
            return null;
        }
    }
}

/// <summary>Reading files that the browser Essentials hand out.</summary>
public static class OouiFileExtensions
{
    /// <summary>
    /// Opens a picked or shared file for reading. In the browser, MAUI's own
    /// <see cref="FileBase.OpenReadAsync"/> is not available (it is internal to the platform builds of MAUI);
    /// this reads the copy in the app's file system instead. Everywhere else it calls OpenReadAsync, so shared
    /// app code can use it on every platform.
    /// </summary>
    public static Task<Stream> OpenReadStreamAsync(this FileBase file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (OperatingSystem.IsBrowser() || (!string.IsNullOrEmpty(file.FullPath) && file.FullPath.StartsWith(BrowserFiles.PickedDirectory, StringComparison.Ordinal)))
            return Task.FromResult<Stream>(File.OpenRead(file.FullPath));
        return file.OpenReadAsync();
    }
}
