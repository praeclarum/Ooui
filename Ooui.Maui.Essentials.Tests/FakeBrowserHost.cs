namespace Ooui.Maui.Essentials.Tests;

/// <summary>A browser in memory: storage is a dictionary, and every call the page would get is recorded.</summary>
sealed class FakeBrowserHost : IBrowserHost
{
    public Dictionary<string, string> Storage { get; } = new();
    public List<(string Url, bool NewTab)> Opened { get; } = new();
    public List<PickedFile> Downloads { get; } = new();
    public List<(string Accept, bool Multiple, string? Capture)> Picks { get; } = new();
    public List<(string? Title, string? Text, string? Url, IReadOnlyList<PickedFile> Files)> Shares { get; } = new();
    public List<string> Clipboard { get; } = new();
    public Dictionary<string, byte[]> Site { get; } = new();

    public IReadOnlyList<PickedFile> NextPick { get; set; } = [];
    public ShareOutcome NextShare { get; set; } = ShareOutcome.Shared;
    public bool ClipboardReadAllowed { get; set; } = true;
    public bool? WakeLock { get; private set; }

    BrowserSnapshot snapshot = new() { UserAgent = "Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36", ScreenWidth = 1280, ScreenHeight = 800 };

    public BrowserSnapshot Snapshot => snapshot;

    public event EventHandler<BrowserSnapshot>? SnapshotChanged;

    public void Change(Func<BrowserSnapshot, BrowserSnapshot> change)
    {
        snapshot = change(snapshot);
        SnapshotChanged?.Invoke(this, snapshot);
    }

    public string? GetStorageItem(string key) => Storage.TryGetValue(key, out var value) ? value : null;
    public void SetStorageItem(string key, string value) => Storage[key] = value;
    public void RemoveStorageItem(string key) => Storage.Remove(key);
    public IReadOnlyList<string> GetStorageKeys(string prefix) => Storage.Keys.Where(key => key.StartsWith(prefix, StringComparison.Ordinal)).ToArray();

    public void Open(string url, bool newTab) => Opened.Add((url, newTab));
    public void Download(string fileName, string contentType, byte[] data) => Downloads.Add(new PickedFile(fileName, contentType, data));
    public void OpenFile(string contentType, byte[] data) => Opened.Add(($"blob:{contentType}:{data.Length}", true));

    public Task<IReadOnlyList<PickedFile>> PickFilesAsync(string accept, bool multiple, string? capture)
    {
        Picks.Add((accept, multiple, capture));
        return Task.FromResult(NextPick);
    }

    public Task WriteClipboardAsync(string text)
    {
        Clipboard.Add(text);
        return Task.CompletedTask;
    }

    public Task<string?> ReadClipboardAsync() =>
        ClipboardReadAllowed
            ? Task.FromResult(Clipboard.LastOrDefault())
            : Task.FromException<string?>(new InvalidOperationException("NotAllowedError"));

    public Task<ShareOutcome> ShareAsync(string? title, string? text, string? url, IReadOnlyList<PickedFile> files)
    {
        Shares.Add((title, text, url, files));
        return Task.FromResult(NextShare);
    }

    public Task<bool> SetWakeLockAsync(bool on)
    {
        WakeLock = on;
        return Task.FromResult(true);
    }

    public Task<byte[]?> FetchAsync(string relativeUrl) =>
        Task.FromResult(Site.TryGetValue(relativeUrl, out var data) ? data : null);
}
