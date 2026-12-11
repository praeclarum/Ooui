using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.ApplicationModel.Communication;
using Microsoft.Maui.ApplicationModel.DataTransfer;

namespace Ooui.Maui.Essentials;

/// <summary>
/// <see cref="IClipboard"/> with the async Clipboard API. The browser only lets a page read the clipboard
/// after the user allowed it, and never synchronously, so <see cref="HasText"/> reports whether this app put
/// text there, and <see cref="GetTextAsync"/> falls back to that text when reading is refused.
/// </summary>
sealed class BrowserClipboard(IBrowserHost host) : IClipboard
{
    string? lastText;

    public bool HasText => !string.IsNullOrEmpty(lastText);

    public event EventHandler<EventArgs>? ClipboardContentChanged;

    public async Task SetTextAsync(string? text)
    {
        await host.WriteClipboardAsync(text ?? "");
        lastText = text;
        ClipboardContentChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task<string?> GetTextAsync()
    {
        try
        {
            return await host.ReadClipboardAsync();
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            // Reading needs a permission the user may not have given (or a browser that has readText at all).
            return lastText;
        }
    }
}

/// <summary>
/// <see cref="ILauncher"/>: web addresses open in a new tab, other schemes (mailto:, tel:, sms:, app links)
/// go to the app the system has for them, as a click on a link would. Browsers do not tell whether such an
/// app exists, so CanOpenAsync is true for every absolute URI.
/// </summary>
sealed class BrowserLauncher(IBrowserHost host) : ILauncher
{
    public Task<bool> CanOpenAsync(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        return Task.FromResult(uri.IsAbsoluteUri);
    }

    public Task<bool> OpenAsync(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        if (!uri.IsAbsoluteUri)
            return Task.FromResult(false);
        host.Open(uri.AbsoluteUri, Links.IsWeb(uri));
        return Task.FromResult(true);
    }

    /// <summary>Shows the file in a new tab, where the browser can (PDF, images, text) or offers a download.</summary>
    public Task<bool> OpenAsync(OpenFileRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.File);
        var file = BrowserFiles.Load(request.File);
        host.OpenFile(file.ContentType, file.Data);
        return Task.FromResult(true);
    }

    public Task<bool> TryOpenAsync(Uri uri) => OpenAsync(uri);
}

/// <summary><see cref="IBrowser"/>: every launch mode opens a new browser tab.</summary>
sealed class BrowserBrowser(IBrowserHost host) : IBrowser
{
    public Task<bool> OpenAsync(Uri uri, BrowserLaunchOptions options)
    {
        ArgumentNullException.ThrowIfNull(uri);
        host.Open(uri.AbsoluteUri, newTab: true);
        return Task.FromResult(true);
    }
}

/// <summary>
/// <see cref="IShare"/> with the Web Share API (phones, Safari, Chrome on Windows and ChromeOS). Where a browser
/// has none, text and links go to the clipboard and files are downloaded, so the user can pass them on.
/// </summary>
sealed class BrowserShare(IBrowserHost host, BrowserClipboard clipboard) : IShare
{
    public async Task RequestAsync(ShareTextRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrEmpty(request.Text) && string.IsNullOrEmpty(request.Uri))
            throw new ArgumentException("Both the text and the URI are empty. Share at least one of them.", nameof(request));
        var outcome = await host.ShareAsync(request.Title, request.Text, request.Uri, []);
        if (outcome is ShareOutcome.Unsupported or ShareOutcome.Failed)
            await clipboard.SetTextAsync(string.Join("\n", new[] { request.Text, request.Uri }.Where(part => !string.IsNullOrEmpty(part))));
    }

    public Task RequestAsync(ShareFileRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.File is null)
            throw new ArgumentException("The request has no file.", nameof(request));
        return ShareFilesAsync(request.Title, [request.File]);
    }

    public Task RequestAsync(ShareMultipleFilesRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Files is not { Count: > 0 })
            throw new ArgumentException("The request has no files.", nameof(request));
        return ShareFilesAsync(request.Title, request.Files);
    }

    async Task ShareFilesAsync(string? title, IReadOnlyList<ShareFile> files)
    {
        var loaded = files.Select(BrowserFiles.Load).ToArray();
        var outcome = await host.ShareAsync(title, null, null, loaded);
        if (outcome is ShareOutcome.Unsupported or ShareOutcome.Failed)
        {
            foreach (var file in loaded)
                host.Download(file.Name, file.ContentType, file.Data);
        }
    }
}

/// <summary>
/// <see cref="IEmail"/> with a mailto: link, which opens the user's mail program. A link carries no
/// attachments, so <see cref="EmailMessage.Attachments"/> are left out; an HTML body is sent as its text.
/// </summary>
sealed class BrowserEmail(IBrowserHost host) : IEmail
{
    public bool IsComposeSupported => true;

    public Task ComposeAsync(EmailMessage? message)
    {
        host.Open(Links.MailTo(message), newTab: false);
        return Task.CompletedTask;
    }
}

/// <summary><see cref="ISms"/> with an sms: link, which phones open in their messages app.</summary>
sealed class BrowserSms(IBrowserHost host) : ISms
{
    public bool IsComposeSupported => true;

    public Task ComposeAsync(SmsMessage? message)
    {
        host.Open(Links.Sms(message), newTab: false);
        return Task.CompletedTask;
    }
}

/// <summary><see cref="IPhoneDialer"/> with a tel: link: phones dial, desktops offer a calling app.</summary>
sealed class BrowserPhoneDialer(IBrowserHost host) : IPhoneDialer
{
    public bool IsSupported => true;

    public void Open(string number)
    {
        ArgumentNullException.ThrowIfNull(number);
        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("The phone number is empty.", nameof(number));
        host.Open(Links.Tel(number), newTab: false);
    }
}

static partial class Links
{
    public static bool IsWeb(Uri uri) =>
        uri.Scheme is "http" or "https" or "ftp" or "blob" or "data" or "file";

    public static string MailTo(EmailMessage? message)
    {
        if (message is null)
            return "mailto:";
        var builder = new StringBuilder("mailto:");
        builder.Append(string.Join(",", (message.To ?? []).Where(NotEmpty).Select(Escape)));
        var query = new List<string>();
        AddList(query, "cc", message.Cc);
        AddList(query, "bcc", message.Bcc);
        if (!string.IsNullOrEmpty(message.Subject))
            query.Add("subject=" + Escape(message.Subject));
        var body = message.BodyFormat == EmailBodyFormat.Html ? PlainText(message.Body) : message.Body;
        if (!string.IsNullOrEmpty(body))
            query.Add("body=" + Escape(body));
        if (query.Count > 0)
            builder.Append('?').Append(string.Join("&", query));
        return builder.ToString();
    }

    public static string Sms(SmsMessage? message)
    {
        var builder = new StringBuilder("sms:");
        if (message is null)
            return builder.ToString();
        builder.Append(string.Join(",", (message.Recipients ?? []).Where(NotEmpty).Select(Number)));
        if (!string.IsNullOrEmpty(message.Body))
            builder.Append("?body=").Append(Escape(message.Body));
        return builder.ToString();
    }

    public static string Tel(string number) => "tel:" + Number(number);

    // Keeps what a dialer understands: digits, a leading +, and * # , ; for extensions and pauses.
    static string Number(string number) => NotDialable().Replace(number, "");

    static void AddList(List<string> query, string name, List<string>? addresses)
    {
        var list = (addresses ?? []).Where(NotEmpty).ToArray();
        if (list.Length > 0)
            query.Add($"{name}={string.Join(",", list.Select(Escape))}");
    }

    static string PlainText(string? html)
    {
        if (string.IsNullOrEmpty(html))
            return "";
        var text = LineBreaks().Replace(html, "\n");
        text = Tags().Replace(text, "");
        return System.Net.WebUtility.HtmlDecode(text).Trim();
    }

    static bool NotEmpty(string? value) => !string.IsNullOrWhiteSpace(value);

    static string Escape(string value) => Uri.EscapeDataString(value);

    [GeneratedRegex(@"[^\d+*#,;]")]
    private static partial Regex NotDialable();

    [GeneratedRegex(@"<\s*(br|/p|/div|/li|/h\d)\s*/?\s*>", RegexOptions.IgnoreCase)]
    private static partial Regex LineBreaks();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex Tags();
}
