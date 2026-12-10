using System.Text.Json;
using Microsoft.Maui;

namespace Ooui.Maui.Handlers;

/// <summary>
/// Shows a <see cref="IHybridWebView"/>: the page <c>{HybridRoot}/{DefaultFile}</c> (by default
/// <c>wwwroot/index.html</c>), loaded from the site the app is served from, runs in an iframe with MAUI's own
/// <c>hybridwebview.js</c>. So the page's <c>window.HybridWebView.SendRawMessage</c> and <c>InvokeDotNet</c> reach
/// <c>RawMessageReceived</c> and the <c>InvokeJavaScriptTarget</c>, and the app's <c>SendRawMessage</c>,
/// <c>InvokeJavaScriptAsync</c> and <c>EvaluateJavaScriptAsync</c> reach the page, as on the other platforms. The
/// files must be served by the host: publish the hybrid root next to the WebAssembly app, or serve it as static
/// files from ASP.NET Core.
/// </summary>
public class HybridWebViewHandler : OouiViewHandler<IHybridWebView, Iframe>
{
    public static readonly IPropertyMapper<IHybridWebView, HybridWebViewHandler> Mapper =
        new PropertyMapper<IHybridWebView, HybridWebViewHandler>(OouiViewMapper.Mapper)
        {
            [nameof(IHybridWebView.HybridRoot)] = MapPage,
            [nameof(IHybridWebView.DefaultFile)] = MapPage,
        };

    public static readonly CommandMapper<IHybridWebView, HybridWebViewHandler> CommandMapper = new(OouiViewMapper.CommandMapper)
    {
        [nameof(IHybridWebView.SendRawMessage)] = MapSendRawMessage,
        [nameof(IHybridWebView.EvaluateJavaScriptAsync)] = MapEvaluateJavaScriptAsync,
        [nameof(IHybridWebView.InvokeJavaScriptAsync)] = MapInvokeJavaScriptAsync,
    };

    public const string ClassName = "ooui-hybridwebview";

    static readonly Lazy<string> bridgeScript = new(() =>
    {
        // MAUI embeds its bridge script in Microsoft.Maui.dll for every target.
        var assembly = typeof(IHybridWebView).Assembly;
        var name = assembly.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith("hybridwebview.js", StringComparison.OrdinalIgnoreCase));
        if (name is null)
            return string.Empty;
        using var stream = assembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    });

    readonly List<string> queued = [];
    readonly Dictionary<string, TaskCompletionSource<string?>> invocations = new();
    int nextInvocation;
    bool ready;
    string? loadedPage;
    FrameScripts? scripts;

    public HybridWebViewHandler() : base(Mapper, CommandMapper) { }

    /// <summary>The page the frame loads, relative to the app's address.</summary>
    public string PageUrl
    {
        get
        {
            var root = (VirtualView?.HybridRoot ?? "wwwroot").Trim('/');
            var file = (VirtualView?.DefaultFile ?? "index.html").TrimStart('/');
            return root.Length == 0 ? file : root + "/" + file;
        }
    }

    /// <summary>Whether the page has loaded and receives messages (earlier messages wait for it).</summary>
    public bool IsReady => ready;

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
        platformView.AddEventListener("oouihybrid", OnHybridEvent);
        // The page is loaded once the frame is in the browser's document: its first size report says so.
        platformView.AddEventListener("oouiresize", OnFirstLayout);
    }

    bool inDocument;

    void OnFirstLayout(object? sender, TargetEventArgs args)
    {
        if (inDocument)
            return;
        inDocument = true;
        loadedPage = null;
        MapPage(this, VirtualView);
    }

    protected override void DisconnectHandler(Iframe platformView)
    {
        platformView.RemoveEventListener("oouihybrid", OnHybridEvent);
        platformView.RemoveEventListener("oouiresize", OnFirstLayout);
        scripts?.Detach();
        scripts = null;
        lock (invocations)
        {
            foreach (var task in invocations.Values)
                task.TrySetCanceled();
            invocations.Clear();
        }
        base.DisconnectHandler(platformView);
    }

    public static void MapPage(HybridWebViewHandler handler, IHybridWebView view)
    {
        // A call to an element the browser does not have yet would be lost: the page loads on the first layout.
        if (!handler.inDocument)
            return;
        var page = handler.PageUrl;
        if (page == handler.loadedPage)
            return;
        handler.loadedPage = page;
        handler.ready = false;
        handler.PlatformView.Call("oouiHybridLoad", page, bridgeScript.Value);
    }

    public static void MapSendRawMessage(HybridWebViewHandler handler, IHybridWebView view, object? args)
    {
        if (args is HybridWebViewRawMessage { Message: { } message })
            handler.Post(message);
        else if (args is string text)
            handler.Post(text);
    }

    public static async void MapEvaluateJavaScriptAsync(HybridWebViewHandler handler, IHybridWebView view, object? args)
    {
        if (args is not EvaluateJavaScriptAsyncRequest request)
            return;
        try
        {
            var result = await handler.EvaluateAsync(request.Script);
            request.TrySetResult(result!);
        }
        catch (Exception ex)
        {
            request.TrySetException(ex);
        }
    }

    public static async void MapInvokeJavaScriptAsync(HybridWebViewHandler handler, IHybridWebView view, object? args)
    {
        if (args is not HybridWebViewInvokeJavaScriptRequest request)
            return;
        try
        {
            request.TrySetResult(await handler.InvokeJavaScriptAsync(request));
        }
        catch (Exception ex)
        {
            request.TrySetException(ex);
        }
    }

    /// <summary>The result of a script, as MAUI's handlers give it: the JSON of its value without quotes, or null.</summary>
    async Task<string?> EvaluateAsync(string script)
    {
        await WhenReady();
        if (scripts is null)
            return null;
        var result = await scripts.EvaluateAsync(script, json: true);
        if (result is null or "null" or "undefined")
            return null;
        if (result.Length >= 2 && result[0] == '"' && result[^1] == '"')
        {
            using var document = JsonDocument.Parse(result);
            return document.RootElement.GetString();
        }
        return result;
    }

    async Task<object?> InvokeJavaScriptAsync(HybridWebViewInvokeJavaScriptRequest request)
    {
        var task = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        string id;
        lock (invocations)
        {
            id = (++nextInvocation).ToString(System.Globalization.CultureInfo.InvariantCulture);
            invocations[id] = task;
        }
        var parameters = request.ParamValues is null
            ? string.Empty
            : string.Join(", ", request.ParamValues.Select((value, i) =>
                value is null ? "null" : JsonSerializer.Serialize(value, request.ParamJsonTypeInfos![i]!)));
        await WhenReady();
        scripts?.Run($"window.HybridWebView.__InvokeJavaScript({id}, {request.MethodName}, [{parameters}])");
        var json = await task.Task;
        if (json is null or "null" or "undefined" || request.ReturnTypeJsonTypeInfo is null)
            return null;
        return JsonSerializer.Deserialize(json, request.ReturnTypeJsonTypeInfo);
    }

    readonly List<TaskCompletionSource> readyWaiters = [];

    Task WhenReady()
    {
        if (ready)
            return Task.CompletedTask;
        var waiter = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (readyWaiters) readyWaiters.Add(waiter);
        return waiter.Task;
    }

    void Post(string message)
    {
        if (!ready)
        {
            lock (queued) queued.Add(message);
            return;
        }
        PlatformView.Call("oouiHybridPost", message);
    }

    void OnHybridEvent(object? sender, TargetEventArgs args)
    {
        switch (args.GetString("kind"))
        {
            case "ready":
                MarkReady();
                break;
            case "message" when args.GetString("message") is { } message:
                Receive(message);
                break;
            case "invoke" when args.GetString("id") is { } id:
                _ = InvokeDotNetAsync(id, args.GetString("body"));
                break;
        }
    }

    /// <summary>The page has loaded: messages and scripts that waited for it go out. Tests call this instead of a browser.</summary>
    public void MarkReady()
    {
        ready = true;
        string[] messages;
        lock (queued)
        {
            messages = queued.ToArray();
            queued.Clear();
        }
        foreach (var message in messages)
            PlatformView.Call("oouiHybridPost", message);
        TaskCompletionSource[] waiters;
        lock (readyWaiters)
        {
            waiters = readyWaiters.ToArray();
            readyWaiters.Clear();
        }
        foreach (var waiter in waiters)
            waiter.TrySetResult();
    }

    /// <summary>A message from the page's bridge, <c>type|content</c> as MAUI's script sends it. Tests call this instead of a browser.</summary>
    public void Receive(string rawMessage)
    {
        var pipe = rawMessage.IndexOf('|');
        if (pipe < 0)
            return;
        var type = rawMessage[..pipe];
        var content = rawMessage[(pipe + 1)..];
        switch (type)
        {
            case "__RawMessage":
                VirtualView?.RawMessageReceived(Uri.UnescapeDataString(content));
                break;
            case "__InvokeJavaScriptCompleted":
            case "__InvokeJavaScriptFailed":
                var second = content.IndexOf('|');
                if (second < 0)
                    return;
                var id = content[..second];
                var result = content[(second + 1)..];
                TaskCompletionSource<string?>? task;
                lock (invocations)
                {
                    if (!invocations.Remove(id, out task))
                        return;
                }
                if (type == "__InvokeJavaScriptCompleted")
                    task.TrySetResult(result);
                else
                    task.TrySetException(new InvalidOperationException($"InvokeJavaScriptAsync threw an exception: {ErrorMessage(result)}"));
                break;
        }
    }

    static string ErrorMessage(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.TryGetProperty("Message", out var message) ? message.GetString() ?? json : json;
        }
        catch (JsonException)
        {
            return json;
        }
    }

    // Written by hand: reflection-based serialization is off in trimmed WebAssembly apps.
    static string Reply(Action<Utf8JsonWriter> write)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            write(writer);
            writer.WriteEndObject();
        }
        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>Answers the page's <c>InvokeDotNet</c>: calls the method on <c>InvokeJavaScriptTarget</c>.</summary>
    async Task InvokeDotNetAsync(string id, string? body)
    {
        string reply;
        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
            var root = document.RootElement;
            var method = root.TryGetProperty("MethodName", out var name) ? name.GetString() : null;
            if (string.IsNullOrEmpty(method))
                throw new InvalidOperationException("The invoke data did not provide a method name.");
            var parameters = root.TryGetProperty("ParamValues", out var values) && values.ValueKind == JsonValueKind.Array
                ? values.EnumerateArray().Select(value => value.GetString() ?? "null").ToArray()
                : null;
            var json = await VirtualView.Invoker.InvokeMethodAsync(method, parameters);
            reply = Reply(writer =>
            {
                // The bridge parses Result as JSON text, so it travels as a string.
                writer.WriteString("Result", json);
                writer.WriteBoolean("IsJson", json is not null);
                writer.WriteBoolean("IsError", false);
            });
        }
        catch (Exception ex)
        {
            var error = ex is System.Reflection.TargetInvocationException { InnerException: { } inner } ? inner : ex;
            reply = Reply(writer =>
            {
                writer.WriteBoolean("IsError", true);
                writer.WriteString("ErrorMessage", error.Message);
                writer.WriteString("ErrorType", error.GetType().Name);
                writer.WriteString("ErrorStackTrace", error.StackTrace);
            });
        }
        PlatformView?.Call("oouiHybridReply", id, reply);
    }
}
