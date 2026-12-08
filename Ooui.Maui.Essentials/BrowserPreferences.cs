using System.Globalization;
using Microsoft.Maui.Storage;

namespace Ooui.Maui.Essentials;

/// <summary>
/// <see cref="IPreferences"/> in the page's <c>localStorage</c>. Keys are prefixed with the app's name, so two
/// apps served from the same site (one origin) keep apart, and with the shared name, so Clear(sharedName)
/// removes exactly one group. Values are stored as invariant text.
/// </summary>
sealed class BrowserPreferences : IPreferences
{
    readonly IBrowserHost host;
    readonly string appPrefix;

    public BrowserPreferences(IBrowserHost host, string appName)
    {
        this.host = host;
        appPrefix = $"ooui:{appName}:";
    }

    string GroupPrefix(string? sharedName) => $"{appPrefix}{sharedName ?? ""}:";

    string StorageKey(string key, string? sharedName)
    {
        ArgumentNullException.ThrowIfNull(key);
        return GroupPrefix(sharedName) + key;
    }

    public bool ContainsKey(string key, string? sharedName = null) => host.GetStorageItem(StorageKey(key, sharedName)) is not null;

    public void Remove(string key, string? sharedName = null) => host.RemoveStorageItem(StorageKey(key, sharedName));

    public void Clear(string? sharedName = null)
    {
        foreach (var key in host.GetStorageKeys(GroupPrefix(sharedName)))
            host.RemoveStorageItem(key);
    }

    public void Set<T>(string key, T value, string? sharedName = null)
    {
        var storageKey = StorageKey(key, sharedName);
        if (value is null)
        {
            // As on the other platforms, setting null removes the preference.
            host.RemoveStorageItem(storageKey);
            return;
        }
        host.SetStorageItem(storageKey, Write(value));
    }

    public T Get<T>(string key, T defaultValue, string? sharedName = null)
    {
        var text = host.GetStorageItem(StorageKey(key, sharedName));
        if (text is null)
            return defaultValue;
        try
        {
            return Read<T>(text);
        }
        catch (FormatException)
        {
            return defaultValue;
        }
        catch (OverflowException)
        {
            return defaultValue;
        }
    }

    static string Write<T>(T value) => value switch
    {
        string text => text,
        bool flag => flag ? "true" : "false",
        int or long or short or float or double or decimal => ((IFormattable)value).ToString(null, CultureInfo.InvariantCulture),
        DateTime date => date.ToString("O", CultureInfo.InvariantCulture),
        DateTimeOffset date => date.ToString("O", CultureInfo.InvariantCulture),
        _ => throw Unsupported(typeof(T)),
    };

    static T Read<T>(string text)
    {
        var type = typeof(T);
        object value;
        if (type == typeof(string)) value = text;
        else if (type == typeof(bool)) value = bool.Parse(text);
        else if (type == typeof(int)) value = int.Parse(text, CultureInfo.InvariantCulture);
        else if (type == typeof(long)) value = long.Parse(text, CultureInfo.InvariantCulture);
        else if (type == typeof(short)) value = short.Parse(text, CultureInfo.InvariantCulture);
        else if (type == typeof(float)) value = float.Parse(text, CultureInfo.InvariantCulture);
        else if (type == typeof(double)) value = double.Parse(text, CultureInfo.InvariantCulture);
        else if (type == typeof(decimal)) value = decimal.Parse(text, CultureInfo.InvariantCulture);
        else if (type == typeof(DateTime)) value = DateTime.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
        else if (type == typeof(DateTimeOffset)) value = DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
        else throw Unsupported(type);
        return (T)value;
    }

    static NotSupportedException Unsupported(Type type) =>
        new($"Preferences cannot store {type.Name}. Supported are string, bool, int, long, short, float, double, decimal, DateTime and DateTimeOffset.");
}
