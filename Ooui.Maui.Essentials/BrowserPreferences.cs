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
        object value =
            type == typeof(string) ? text :
            type == typeof(bool) ? bool.Parse(text) :
            type == typeof(int) ? int.Parse(text, CultureInfo.InvariantCulture) :
            type == typeof(long) ? long.Parse(text, CultureInfo.InvariantCulture) :
            type == typeof(short) ? short.Parse(text, CultureInfo.InvariantCulture) :
            type == typeof(float) ? float.Parse(text, CultureInfo.InvariantCulture) :
            type == typeof(double) ? double.Parse(text, CultureInfo.InvariantCulture) :
            type == typeof(decimal) ? decimal.Parse(text, CultureInfo.InvariantCulture) :
            type == typeof(DateTime) ? DateTime.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind) :
            type == typeof(DateTimeOffset) ? DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind) :
            throw Unsupported(type);
        return (T)value;
    }

    static NotSupportedException Unsupported(Type type) =>
        new($"Preferences cannot store {type.Name}. Supported are string, bool, int, long, short, float, double, decimal, DateTime and DateTimeOffset.");
}
