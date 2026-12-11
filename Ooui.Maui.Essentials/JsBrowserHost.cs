using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;

namespace Ooui.Maui.Essentials;

/// <summary>
/// The page side of the Essentials in a WebAssembly app. A small script is evaluated once and keeps its
/// functions on <c>globalThis.__oouiEssentials</c>; the calls below go straight to them, so reads such as
/// Preferences.Get stay synchronous as MAUI defines them.
/// </summary>
[SupportedOSPlatform("browser")]
sealed partial class JsBrowserHost : IBrowserHost
{
    static readonly HttpClient http = new();

    BrowserSnapshot snapshot;

    public JsBrowserHost()
    {
        Interop.Eval(Script);
        snapshot = BrowserSnapshot.Parse(Interop.Snapshot());
        Interop.Watch(OnBrowserChanged);
    }

    public BrowserSnapshot Snapshot => snapshot;

    public event EventHandler<BrowserSnapshot>? SnapshotChanged;

    void OnBrowserChanged(string json)
    {
        snapshot = BrowserSnapshot.Parse(json);
        SnapshotChanged?.Invoke(this, snapshot);
    }

    public string? GetStorageItem(string key) => Interop.StorageGet(key);

    public void SetStorageItem(string key, string value)
    {
        if (!Interop.StorageSet(key, value))
            throw new InvalidOperationException("The browser did not store the preference. Its storage may be full or switched off.");
    }

    public void RemoveStorageItem(string key) => Interop.StorageRemove(key);

    public IReadOnlyList<string> GetStorageKeys(string prefix)
    {
        using var document = JsonDocument.Parse(Interop.StorageKeys(prefix));
        return document.RootElement.EnumerateArray().Select(key => key.GetString() ?? "").ToArray();
    }

    public void Open(string url, bool newTab) => Interop.Open(url, newTab);

    public void Download(string fileName, string contentType, byte[] data) =>
        Interop.Download(fileName, contentType, Convert.ToBase64String(data));

    public void OpenFile(string contentType, byte[] data) =>
        Interop.OpenBlob(contentType, Convert.ToBase64String(data));

    public async Task<IReadOnlyList<PickedFile>> PickFilesAsync(string accept, bool multiple, string? capture)
    {
        var json = await Interop.PickFiles(accept, multiple, capture ?? "");
        var files = new List<PickedFile>();
        using var document = JsonDocument.Parse(json);
        foreach (var file in document.RootElement.EnumerateArray())
        {
            files.Add(new PickedFile(
                file.GetProperty("name").GetString() ?? "file",
                file.GetProperty("type").GetString() ?? "",
                Convert.FromBase64String(file.GetProperty("data").GetString() ?? "")));
        }
        return files;
    }

    public Task WriteClipboardAsync(string text) => Interop.ClipboardWrite(text);

    public async Task<string?> ReadClipboardAsync() => await Interop.ClipboardRead();

    public async Task<ShareOutcome> ShareAsync(string? title, string? text, string? url, IReadOnlyList<PickedFile> files)
    {
        var json = new StringBuilder("[");
        for (var i = 0; i < files.Count; i++)
        {
            if (i > 0)
                json.Append(',');
            json.Append("{\"name\":\"").Append(JsonEncodedText.Encode(files[i].Name).ToString())
                .Append("\",\"type\":\"").Append(JsonEncodedText.Encode(files[i].ContentType).ToString())
                .Append("\",\"data\":\"").Append(Convert.ToBase64String(files[i].Data)).Append("\"}");
        }
        json.Append(']');
        return await Interop.Share(title ?? "", text ?? "", url ?? "", json.ToString()) switch
        {
            "shared" => ShareOutcome.Shared,
            "aborted" => ShareOutcome.Cancelled,
            "unsupported" => ShareOutcome.Unsupported,
            _ => ShareOutcome.Failed,
        };
    }

    public Task<bool> SetWakeLockAsync(bool on) => Interop.WakeLock(on);

    public async Task<byte[]?> FetchAsync(string relativeUrl)
    {
        var address = Uri.TryCreate(snapshot.Href, UriKind.Absolute, out var page)
            ? new Uri(page, relativeUrl)
            : new Uri(relativeUrl, UriKind.RelativeOrAbsolute);
        using var response = await http.GetAsync(address);
        return response.IsSuccessStatusCode ? await response.Content.ReadAsByteArrayAsync() : null;
    }

    static partial class Interop
    {
        [JSImport("globalThis.eval")]
        public static partial void Eval(string code);

        [JSImport("globalThis.__oouiEssentials.snapshot")]
        public static partial string Snapshot();

        [JSImport("globalThis.__oouiEssentials.watch")]
        public static partial void Watch([JSMarshalAs<JSType.Function<JSType.String>>] Action<string> changed);

        [JSImport("globalThis.__oouiEssentials.storageGet")]
        public static partial string? StorageGet(string key);

        [JSImport("globalThis.__oouiEssentials.storageSet")]
        public static partial bool StorageSet(string key, string value);

        [JSImport("globalThis.__oouiEssentials.storageRemove")]
        public static partial void StorageRemove(string key);

        [JSImport("globalThis.__oouiEssentials.storageKeys")]
        public static partial string StorageKeys(string prefix);

        [JSImport("globalThis.__oouiEssentials.open")]
        public static partial void Open(string url, bool newTab);

        [JSImport("globalThis.__oouiEssentials.download")]
        public static partial void Download(string name, string type, string base64);

        [JSImport("globalThis.__oouiEssentials.openBlob")]
        public static partial void OpenBlob(string type, string base64);

        [JSImport("globalThis.__oouiEssentials.pickFiles")]
        [return: JSMarshalAs<JSType.Promise<JSType.String>>]
        public static partial Task<string> PickFiles(string accept, bool multiple, string capture);

        [JSImport("globalThis.__oouiEssentials.clipboardWrite")]
        [return: JSMarshalAs<JSType.Promise<JSType.Void>>]
        public static partial Task ClipboardWrite(string text);

        [JSImport("globalThis.__oouiEssentials.clipboardRead")]
        [return: JSMarshalAs<JSType.Promise<JSType.String>>]
        public static partial Task<string> ClipboardRead();

        [JSImport("globalThis.__oouiEssentials.share")]
        [return: JSMarshalAs<JSType.Promise<JSType.String>>]
        public static partial Task<string> Share(string title, string text, string url, string filesJson);

        [JSImport("globalThis.__oouiEssentials.wakeLock")]
        [return: JSMarshalAs<JSType.Promise<JSType.Boolean>>]
        public static partial Task<bool> WakeLock(bool on);
    }

    // Kept in one place so the whole page side can be read at once. It only uses standard Web APIs and
    // degrades where a browser lacks one (no Web Share, no Wake Lock, no cancel event on file inputs).
    const string Script = """
        (() => {
          if (globalThis.__oouiEssentials) return;
          const toBase64 = buffer => {
            const bytes = new Uint8Array(buffer);
            let text = "";
            for (let i = 0; i < bytes.length; i += 0x8000)
              text += String.fromCharCode.apply(null, bytes.subarray(i, i + 0x8000));
            return btoa(text);
          };
          const fromBase64 = base64 => {
            const text = atob(base64);
            const bytes = new Uint8Array(text.length);
            for (let i = 0; i < text.length; i++) bytes[i] = text.charCodeAt(i);
            return bytes;
          };
          const dark = matchMedia("(prefers-color-scheme: dark)");
          const coarse = matchMedia("(pointer: coarse)");
          const snapshot = () => {
            const hints = navigator.userAgentData;
            const connection = navigator.connection;
            const orientation = screen.orientation;
            return JSON.stringify({
              userAgent: navigator.userAgent || "",
              vendor: navigator.vendor || "",
              platform: (hints && hints.platform) || "",
              mobile: !!(hints && hints.mobile),
              brands: hints && hints.brands ? hints.brands.map(b => ({ brand: b.brand, version: b.version })) : [],
              language: navigator.language || "",
              online: navigator.onLine !== false,
              connection: (connection && connection.type) || "",
              screenWidth: screen.width || innerWidth,
              screenHeight: screen.height || innerHeight,
              density: devicePixelRatio || 1,
              orientation: (orientation && orientation.type) || "",
              angle: (orientation && orientation.angle) || 0,
              dark: dark.matches,
              coarsePointer: coarse.matches,
              webdriver: !!navigator.webdriver,
              direction: getComputedStyle(document.documentElement).direction || "ltr",
              href: location.href,
              title: document.title || ""
            });
          };
          const follow = (href, newTab, download) => {
            const link = document.createElement("a");
            link.href = href;
            if (newTab) { link.target = "_blank"; link.rel = "noopener"; }
            if (download) link.download = download;
            link.style.display = "none";
            document.body.appendChild(link);
            link.click();
            link.remove();
          };
          const blobUrl = (type, base64) => {
            const url = URL.createObjectURL(new Blob([fromBase64(base64)], { type: type || "application/octet-stream" }));
            setTimeout(() => URL.revokeObjectURL(url), 60000);
            return url;
          };
          let wakeLock = null;
          globalThis.__oouiEssentials = {
            snapshot,
            watch: changed => {
              const fire = () => changed(snapshot());
              addEventListener("online", fire);
              addEventListener("offline", fire);
              addEventListener("resize", fire);
              dark.addEventListener("change", fire);
              coarse.addEventListener("change", fire);
              if (screen.orientation) screen.orientation.addEventListener("change", fire);
              if (navigator.connection && navigator.connection.addEventListener) navigator.connection.addEventListener("change", fire);
            },
            storageGet: key => { try { return localStorage.getItem(key); } catch { return null; } },
            storageSet: (key, value) => { try { localStorage.setItem(key, value); return true; } catch { return false; } },
            storageRemove: key => { try { localStorage.removeItem(key); } catch { } },
            storageKeys: prefix => {
              const keys = [];
              try {
                for (let i = 0; i < localStorage.length; i++) {
                  const key = localStorage.key(i);
                  if (key !== null && key.startsWith(prefix)) keys.push(key);
                }
              } catch { }
              return JSON.stringify(keys);
            },
            open: (url, newTab) => follow(url, newTab, null),
            download: (name, type, base64) => follow(blobUrl(type, base64), false, name || "download"),
            openBlob: (type, base64) => follow(blobUrl(type, base64), true, null),
            pickFiles: (accept, multiple, capture) => new Promise(resolve => {
              const input = document.createElement("input");
              input.type = "file";
              if (accept) input.accept = accept;
              input.multiple = multiple;
              if (capture) input.setAttribute("capture", capture);
              // Off-screen rather than display:none, which some browsers refuse to open.
              input.style.cssText = "position:fixed;left:-1000px;top:0;width:1px;height:1px;opacity:0";
              document.body.appendChild(input);
              let settled = false;
              const finish = async () => {
                if (settled) return;
                settled = true;
                const files = [];
                for (const file of Array.from(input.files || [])) {
                  files.push({ name: file.name, type: file.type || "", data: toBase64(await file.arrayBuffer()) });
                }
                input.remove();
                resolve(JSON.stringify(files));
              };
              input.addEventListener("change", finish);
              input.addEventListener("cancel", finish);
              // Browsers without the cancel event: the page gets the focus back when the dialog closes.
              addEventListener("focus", () => setTimeout(() => { if (!input.files || !input.files.length) finish(); }, 1500), { once: true });
              input.click();
            }),
            clipboardWrite: text => navigator.clipboard.writeText(text),
            clipboardRead: () => navigator.clipboard.readText(),
            share: async (title, text, url, filesJson) => {
              const data = {};
              if (title) data.title = title;
              if (text) data.text = text;
              if (url) data.url = url;
              const files = JSON.parse(filesJson || "[]");
              if (files.length) data.files = files.map(f => new File([fromBase64(f.data)], f.name, { type: f.type }));
              if (typeof navigator.share !== "function" || (navigator.canShare && !navigator.canShare(data))) return "unsupported";
              try { await navigator.share(data); return "shared"; }
              catch (error) { return error && error.name === "AbortError" ? "aborted" : "failed"; }
            },
            wakeLock: async on => {
              try {
                if (on) {
                  if (!wakeLock && navigator.wakeLock) wakeLock = await navigator.wakeLock.request("screen");
                  return !!wakeLock;
                }
                if (wakeLock) { await wakeLock.release(); wakeLock = null; }
                return true;
              } catch { return false; }
            }
          };
        })();
        """;
}
