using Microsoft.Maui;

namespace Ooui.Maui.Handlers;

/// <summary>
/// Runs scripts in an iframe and hands their results back: the browser answers <c>oouiEval</c> with an
/// <c>oouievalresult</c> event that names the request.
/// </summary>
internal sealed class FrameScripts
{
    readonly Iframe frame;
    readonly Dictionary<string, TaskCompletionSource<string?>> pending = new();
    int next;

    public FrameScripts(Iframe frame)
    {
        this.frame = frame;
        frame.AddEventListener("oouievalresult", OnResult);
    }

    public void Detach()
    {
        frame.RemoveEventListener("oouievalresult", OnResult);
        lock (pending)
        {
            foreach (var task in pending.Values)
                task.TrySetCanceled();
            pending.Clear();
        }
    }

    /// <summary>Runs a script without waiting for it.</summary>
    public void Run(string script) => frame.Call("oouiEval", "", script, false);

    /// <summary>
    /// Runs a script and returns its value: a string as it is, anything else as JSON (always JSON with
    /// <paramref name="json"/>); null when it has none or when the frame's page is from another origin.
    /// </summary>
    public Task<string?> EvaluateAsync(string script, bool json = false)
    {
        var task = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        string id;
        lock (pending)
        {
            id = (++next).ToString(System.Globalization.CultureInfo.InvariantCulture);
            pending[id] = task;
        }
        frame.Call("oouiEval", id, script, json);
        return task.Task;
    }

    void OnResult(object? sender, TargetEventArgs args)
    {
        var id = args.GetString("id");
        if (string.IsNullOrEmpty(id))
            return;
        TaskCompletionSource<string?>? task;
        lock (pending)
        {
            if (!pending.Remove(id, out task))
                return;
        }
        task.TrySetResult(args.GetString("result"));
    }

    /// <summary>Completes a pending script as the browser would. Tests call this instead of a browser.</summary>
    public void Complete(string id, string? result)
    {
        TaskCompletionSource<string?>? task;
        lock (pending)
        {
            if (!pending.Remove(id, out task))
                return;
        }
        task.TrySetResult(result);
    }

    public IReadOnlyCollection<string> PendingIds
    {
        get { lock (pending) return pending.Keys.ToArray(); }
    }
}

/// <summary>
/// Shows a <see cref="IWebView"/> as an iframe. <c>UrlWebViewSource</c> sets its address, <c>HtmlWebViewSource</c>
/// its document (with <c>BaseUrl</c> as the base for relative links). <c>Navigating</c> runs before every load the
/// app starts, before link clicks in pages from the app's own origin (HTML sources included) and for back and
/// forward, and can cancel them; <c>Navigated</c> follows when the frame has loaded. Back and forward use a
/// history the handler keeps, since a page from another origin does not tell the app where it went.
/// <c>Eval</c> and <c>EvaluateJavaScriptAsync</c> run in the frame's page (same origin only; another origin's page
/// gives null). Sites that forbid framing (<c>X-Frame-Options</c>) stay empty, and the browser's own user agent
/// and cookies apply.
/// </summary>
public class WebViewHandler : OouiViewHandler<IWebView, Iframe>, IWebViewDelegate
{
    public static readonly IPropertyMapper<IWebView, WebViewHandler> Mapper =
        new PropertyMapper<IWebView, WebViewHandler>(OouiViewMapper.Mapper)
        {
            [nameof(IWebView.Source)] = MapSource,
        };

    public static readonly CommandMapper<IWebView, WebViewHandler> CommandMapper = new(OouiViewMapper.CommandMapper)
    {
        [nameof(IWebView.GoBack)] = (handler, _, _) => handler.GoBack(),
        [nameof(IWebView.GoForward)] = (handler, _, _) => handler.GoForward(),
        [nameof(IWebView.Reload)] = (handler, _, _) => handler.Reload(),
        [nameof(IWebView.Eval)] = (handler, _, args) => { if (args is string script) handler.scripts?.Run(script); },
        [nameof(IWebView.EvaluateJavaScriptAsync)] = MapEvaluateJavaScriptAsync,
    };

    public const string ClassName = "ooui-webview";

    // A page the app loaded: an address, or a document with its base.
    sealed record HistoryEntry(string? Url, string? Html, string? BaseUrl);

    readonly List<HistoryEntry> history = [];
    int index = -1;
    WebNavigationEvent pendingEvent = WebNavigationEvent.NewPage;
    FrameScripts? scripts;

    public WebViewHandler() : base(Mapper, CommandMapper) { }

    /// <summary>The address or document the frame shows (an HTML document reports its base, or <c>about:srcdoc</c>).</summary>
    public string? CurrentUrl => index >= 0 ? history[index].Url ?? history[index].BaseUrl ?? "about:srcdoc" : null;

    protected override Iframe CreatePlatformView()
    {
        var frame = new Iframe { ClassName = ClassName };
        frame.SetAttribute("title", "Web content");
        return frame;
    }

    protected override void ConnectHandler(Iframe platformView)
    {
        base.ConnectHandler(platformView);
        scripts = new FrameScripts(platformView);
        platformView.AddEventListener("load", OnLoad);
        platformView.AddEventListener("oouiframe", OnFrameEvent);
    }

    protected override void DisconnectHandler(Iframe platformView)
    {
        platformView.RemoveEventListener("load", OnLoad);
        platformView.RemoveEventListener("oouiframe", OnFrameEvent);
        scripts?.Detach();
        scripts = null;
        base.DisconnectHandler(platformView);
    }

    internal FrameScripts? Scripts => scripts;

    public static void MapSource(WebViewHandler handler, IWebView webView)
    {
        handler.pendingEvent = WebNavigationEvent.NewPage;
        webView.Source?.Load(handler);
    }

    public static async void MapEvaluateJavaScriptAsync(WebViewHandler handler, IWebView webView, object? args)
    {
        if (args is not EvaluateJavaScriptAsyncRequest request)
            return;
        if (handler.scripts is null)
        {
            request.TrySetCanceled();
            return;
        }
        var result = await handler.scripts.EvaluateAsync(request.Script);
        request.TrySetResult(result ?? "null");
    }

    void IWebViewDelegate.LoadUrl(string? url)
    {
        if (string.IsNullOrEmpty(url))
            return;
        Navigate(new HistoryEntry(url, null, null), WebNavigationEvent.NewPage);
    }

    void IWebViewDelegate.LoadHtml(string? html, string? baseUrl) =>
        Navigate(new HistoryEntry(null, html ?? string.Empty, baseUrl), WebNavigationEvent.NewPage);

    void Navigate(HistoryEntry entry, WebNavigationEvent navigationEvent)
    {
        var url = entry.Url ?? entry.BaseUrl ?? "about:srcdoc";
        if (VirtualView.Navigating(navigationEvent, url))
            return;
        if (navigationEvent == WebNavigationEvent.NewPage)
        {
            if (index < history.Count - 1)
                history.RemoveRange(index + 1, history.Count - index - 1);
            history.Add(entry);
            index = history.Count - 1;
        }
        Show(entry, navigationEvent);
    }

    void Show(HistoryEntry entry, WebNavigationEvent navigationEvent)
    {
        pendingEvent = navigationEvent;
        if (entry.Url is not null)
        {
            PlatformView.RemoveAttribute("srcdoc");
            var same = PlatformView.Source == entry.Url;
            PlatformView.Source = entry.Url;
            // Setting the address the frame already has does not change the attribute; the browser loads it again
            // only when it is set again.
            if (same)
                PlatformView.Call("setAttribute", "src", entry.Url);
        }
        else
        {
            var html = entry.Html ?? string.Empty;
            if (!string.IsNullOrEmpty(entry.BaseUrl))
            {
                var baseTag = $"<base href=\"{System.Net.WebUtility.HtmlEncode(entry.BaseUrl)}\">";
                var head = System.Text.RegularExpressions.Regex.Match(html, "<head[^>]*>", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                html = head.Success ? html.Insert(head.Index + head.Length, baseTag) : baseTag + html;
            }
            PlatformView.RemoveAttribute("src");
            PlatformView.SetAttribute("srcdoc", html);
        }
        UpdateHistoryState();
    }

    void UpdateHistoryState()
    {
        VirtualView.CanGoBack = index > 0;
        VirtualView.CanGoForward = index >= 0 && index < history.Count - 1;
    }

    /// <summary>Goes back in the frame's history; tests call it like <c>WebView.GoBack()</c>.</summary>
    public void GoBack()
    {
        if (index <= 0 || VirtualView.Navigating(WebNavigationEvent.Back, Url(history[index - 1])))
            return;
        index--;
        Show(history[index], WebNavigationEvent.Back);
    }

    public void GoForward()
    {
        if (index < 0 || index >= history.Count - 1 || VirtualView.Navigating(WebNavigationEvent.Forward, Url(history[index + 1])))
            return;
        index++;
        Show(history[index], WebNavigationEvent.Forward);
    }

    public void Reload()
    {
        if (index < 0 || VirtualView.Navigating(WebNavigationEvent.Refresh, Url(history[index])))
            return;
        Show(history[index], WebNavigationEvent.Refresh);
    }

    static string Url(HistoryEntry entry) => entry.Url ?? entry.BaseUrl ?? "about:srcdoc";

    void OnLoad(object? sender, TargetEventArgs args)
    {
        if (index < 0)
            return;
        var url = string.IsNullOrEmpty(args.Url) || args.Url is "about:srcdoc" ? Url(history[index]) : args.Url;
        // A page from the app's origin reports its link clicks, so Navigating can cancel them.
        PlatformView.Call("oouiWatchLinks");
        VirtualView.Navigated(pendingEvent, url, WebNavigationResult.Success);
        pendingEvent = WebNavigationEvent.NewPage;
    }

    void OnFrameEvent(object? sender, TargetEventArgs args)
    {
        if (args.GetString("kind") == "navigating" && args.GetString("url") is { Length: > 0 } url)
            Navigate(new HistoryEntry(url, null, null), WebNavigationEvent.NewPage);
    }
}
