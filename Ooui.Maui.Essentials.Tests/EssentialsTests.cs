using System.Text;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.ApplicationModel.Communication;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Hosting;
using Microsoft.Maui.Devices;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.Media;
using Microsoft.Maui.Networking;
using Microsoft.Maui.Storage;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MauiApplication = Microsoft.Maui.Controls.Application;

namespace Ooui.Maui.Essentials.Tests;

[TestClass]
public sealed class InstallationTests
{
    [TestMethod]
    public void StaticEntryPointsAndServicesUseTheBrowser()
    {
        var host = new FakeBrowserHost();
        var app = MauiApp.CreateBuilder().UseMauiApp<MauiApplication>().UseOoui().UseOouiEssentials(host).Build();

        Assert.IsInstanceOfType<BrowserFilePicker>(FilePicker.Default);
        Assert.IsInstanceOfType<BrowserMediaPicker>(MediaPicker.Default);
        Assert.IsInstanceOfType<BrowserPreferences>(Preferences.Default);
        Assert.IsInstanceOfType<BrowserClipboard>(Clipboard.Default);
        Assert.IsInstanceOfType<BrowserLauncher>(Launcher.Default);
        Assert.IsInstanceOfType<BrowserShare>(Share.Default);
        Assert.IsInstanceOfType<BrowserEmail>(Email.Default);
        Assert.IsInstanceOfType<BrowserConnectivity>(Connectivity.Current);
        Assert.IsInstanceOfType<BrowserDeviceDisplay>(DeviceDisplay.Current);
        Assert.IsInstanceOfType<BrowserAppInfo>(AppInfo.Current);
        Assert.IsInstanceOfType<BrowserFileSystem>(FileSystem.Current);
        Assert.AreEqual(OouiDevicePlatform.Browser, DeviceInfo.Current.Platform);
        Assert.AreSame(FilePicker.Default, app.Services.GetService(typeof(IFilePicker)));
        Assert.AreSame(Preferences.Default, app.Services.GetService(typeof(IPreferences)));

        // The static helpers go through the same implementation.
        Preferences.Set("answer", 42);
        Assert.AreEqual(42, Preferences.Get("answer", 0));
    }

    [TestMethod]
    public void OutsideABrowserNothingIsReplaced()
    {
        var builder = MauiApp.CreateBuilder().UseMauiApp<MauiApplication>().UseOoui();
        var before = builder.Services.Count;
        builder.UseOouiEssentials();
        Assert.AreEqual(before, builder.Services.Count);
    }

    [TestMethod]
    public void TheAppThemeFollowsTheBrowser()
    {
        var host = new FakeBrowserHost();
        var app = MauiApp.CreateBuilder().UseMauiApp<MauiApplication>().UseOoui().UseOouiEssentials(host).Build();
        var application = (MauiApplication)app.Services.GetService(typeof(Microsoft.Maui.IApplication))!;
        Assert.AreEqual(AppTheme.Light, application.RequestedTheme);

        host.Change(snapshot => snapshot with { Dark = true });

        Assert.AreEqual(AppTheme.Dark, application.RequestedTheme);
        Assert.AreEqual(AppTheme.Dark, AppInfo.RequestedTheme);
    }
}

[TestClass]
public sealed class PreferencesTests
{
    [TestMethod]
    public void ValuesRoundTripAsInvariantText()
    {
        var host = new FakeBrowserHost();
        var preferences = new BrowserPreferences(host, "Relay");
        var date = new DateTime(2026, 12, 8, 14, 30, 0, DateTimeKind.Utc);

        preferences.Set("theme", "Dark");
        preferences.Set("count", 3);
        preferences.Set("ratio", 0.25);
        preferences.Set("on", true);
        preferences.Set("when", date);

        Assert.AreEqual("Dark", preferences.Get("theme", "Light"));
        Assert.AreEqual(3, preferences.Get("count", 0));
        Assert.AreEqual(0.25, preferences.Get("ratio", 0.0));
        Assert.IsTrue(preferences.Get("on", false));
        Assert.AreEqual(date, preferences.Get("when", DateTime.MinValue));
        Assert.AreEqual("0.25", host.Storage["ooui:Relay::ratio"], "stored without the browser's culture");
    }

    [TestMethod]
    public void SharedNamesAreSeparateGroups()
    {
        var host = new FakeBrowserHost();
        var preferences = new BrowserPreferences(host, "Relay");
        preferences.Set("name", "default group");
        preferences.Set("name", "drafts", "drafts");
        preferences.Set("other", "drafts too", "drafts");

        preferences.Clear("drafts");

        Assert.AreEqual("default group", preferences.Get("name", ""));
        Assert.IsFalse(preferences.ContainsKey("name", "drafts"));
        Assert.IsFalse(preferences.ContainsKey("other", "drafts"));
    }

    [TestMethod]
    public void NullRemovesAndUnreadableValuesFallBack()
    {
        var host = new FakeBrowserHost();
        var preferences = new BrowserPreferences(host, "Relay");
        preferences.Set("theme", "Dark");
        preferences.Set<string?>("theme", null);
        Assert.IsFalse(preferences.ContainsKey("theme"));

        host.Storage["ooui:Relay::count"] = "not a number";
        Assert.AreEqual(7, preferences.Get("count", 7));

        Assert.ThrowsExactly<NotSupportedException>(() => preferences.Set("list", new List<int>()));
    }
}

[TestClass]
public sealed class PickerTests
{
    [TestMethod]
    public void AcceptUsesWhatABrowserUnderstands()
    {
        Assert.AreEqual(".pdf,application/pdf,.csv", BrowserFilePicker.Accept(new BrowserPickOptions(".pdf", "application/pdf", "csv", "com.adobe.pdf", ".PDF")));
        Assert.AreEqual("", BrowserFilePicker.Accept((PickOptions?)null));
        Assert.AreEqual("", BrowserFilePicker.Accept(PickOptions.Default));
    }

    [TestMethod]
    public void OwnFileTypesUseWhatTheOtherPlatformsList()
    {
        // MAUI cannot set up its predefined types here; an own FilePickerFileType still works.
        new FakeBrowserHost().InstallForTest();
        var pdf = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
        {
            [DevicePlatform.WinUI] = [".pdf"],
            [DevicePlatform.Android] = ["application/pdf"],
            [DevicePlatform.iOS] = ["com.adobe.pdf"],
        });
        Assert.AreEqual(".pdf,application/pdf", BrowserFilePicker.Accept(new PickOptions { FileTypes = pdf }));

        var browserFirst = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
        {
            [OouiDevicePlatform.Browser] = [".csv", "text/csv"],
            [DevicePlatform.WinUI] = [".xlsx"],
        });
        var accept = BrowserFilePicker.Accept(browserFirst);
        Assert.IsTrue(accept is ".csv,text/csv" or ".csv,text/csv,.xlsx", accept);
    }

    [TestMethod]
    public async Task APickedFileCanBeReadBack()
    {
        var host = new FakeBrowserHost().InstallForTest();
        host.NextPick = [new PickedFile("report.pdf", "application/pdf", Encoding.UTF8.GetBytes("%PDF-1.7"))];

        var result = await FilePicker.Default.PickAsync(new BrowserPickOptions(".pdf", "application/pdf"));

        Assert.IsNotNull(result);
        Assert.AreEqual("report.pdf", result.FileName);
        Assert.AreEqual("application/pdf", result.ContentType);
        Assert.AreEqual((".pdf,application/pdf", false, (string?)null), host.Picks.Single());
        using var stream = await result.OpenReadStreamAsync();
        using var reader = new StreamReader(stream);
        Assert.AreEqual("%PDF-1.7", await reader.ReadToEndAsync());
    }

    [TestMethod]
    public async Task CancellingGivesNoFile()
    {
        new FakeBrowserHost().InstallForTest();
        Assert.IsNull(await FilePicker.Default.PickAsync());
        Assert.AreEqual(0, (await FilePicker.Default.PickMultipleAsync())!.Count());
    }

    [TestMethod]
    public async Task FileNamesFromTheBrowserStayInsideTheirFolder()
    {
        var host = new FakeBrowserHost().InstallForTest();
        host.NextPick = [new PickedFile("../../etc/notes.txt", "", [1, 2, 3])];

        var result = await FilePicker.Default.PickAsync();

        Assert.AreEqual("notes.txt", result!.FileName);
        Assert.AreEqual("text/plain", result.ContentType, "worked out from the extension when the browser gives none");
        StringAssert.StartsWith(result.FullPath, BrowserFiles.PickedDirectory);
    }

    [TestMethod]
    public async Task MediaPickerLimitsTypesAndCount()
    {
        var host = new FakeBrowserHost().InstallForTest();
        host.NextPick = [new("a.jpg", "image/jpeg", [1]), new("b.jpg", "image/jpeg", [2]), new("c.jpg", "image/jpeg", [3])];

        var photos = await MediaPicker.Default.PickPhotosAsync(new MediaPickerOptions { SelectionLimit = 2 });
        await MediaPicker.Default.CaptureVideoAsync();

        Assert.AreEqual(2, photos.Count);
        Assert.AreEqual(("image/*", true, (string?)null), host.Picks[0]);
        Assert.AreEqual(("video/*", false, "environment"), host.Picks[1]);
    }
}

[TestClass]
public sealed class LinkTests
{
    [TestMethod]
    public async Task EmailBecomesAMailtoLink()
    {
        var host = new FakeBrowserHost().InstallForTest();
        var message = new EmailMessage("Ticket #1042", "Hello Hannah,\nyour invoice is fixed.", "hannah@northwind.example")
        {
            Cc = ["mia@relay.example"],
        };

        await Email.Default.ComposeAsync(message);

        Assert.AreEqual(("mailto:hannah%40northwind.example?cc=mia%40relay.example&subject=Ticket%20%231042&body=Hello%20Hannah%2C%0Ayour%20invoice%20is%20fixed.", false), host.Opened.Single());
    }

    [TestMethod]
    public void HtmlBodiesAreSentAsText()
    {
        var link = Links.MailTo(new EmailMessage { Body = "<p>Hi</p><p>Fixed &amp; done</p>", BodyFormat = EmailBodyFormat.Html });
        Assert.AreEqual("mailto:?body=Hi%0AFixed%20%26%20done", link);
    }

    [TestMethod]
    public async Task SmsAndPhoneUseTheirSchemes()
    {
        var host = new FakeBrowserHost().InstallForTest();
        await Sms.Default.ComposeAsync(new SmsMessage("On my way", ["+49 30 1234-56"]));
        PhoneDialer.Default.Open("+49 (30) 1234 56");

        Assert.AreEqual("sms:+4930123456?body=On%20my%20way", host.Opened[0].Url);
        Assert.AreEqual("tel:+4930123456", host.Opened[1].Url);
        Assert.ThrowsExactly<ArgumentException>(() => PhoneDialer.Default.Open(" "));
    }

    [TestMethod]
    public async Task WebLinksOpenInANewTabOthersInPlace()
    {
        var host = new FakeBrowserHost().InstallForTest();
        Assert.IsTrue(await Launcher.Default.OpenAsync(new Uri("https://praeclarum.github.io/Ooui/")));
        Assert.IsTrue(await Launcher.Default.OpenAsync(new Uri("mailto:hello@example.com")));
        await Browser.Default.OpenAsync(new Uri("https://example.com/help"), BrowserLaunchMode.SystemPreferred);

        CollectionAssert.AreEqual(new[]
        {
            ("https://praeclarum.github.io/Ooui/", true),
            ("mailto:hello@example.com", false),
            ("https://example.com/help", true),
        }, host.Opened);
    }

    [TestMethod]
    public async Task OpeningAFileShowsItsBytes()
    {
        var host = new FakeBrowserHost().InstallForTest();
        var path = Path.Combine(Path.GetTempPath(), $"ooui-open-{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(path, "hello");

        await Launcher.Default.OpenAsync(new OpenFileRequest("Notes", new ReadOnlyFile(path, "text/plain")));

        Assert.AreEqual(("blob:text/plain:5", true), host.Opened.Single());
    }
}

[TestClass]
public sealed class ShareAndClipboardTests
{
    [TestMethod]
    public async Task WithoutWebShareTextGoesToTheClipboard()
    {
        var host = new FakeBrowserHost().InstallForTest();
        host.NextShare = ShareOutcome.Unsupported;

        await Share.Default.RequestAsync(new ShareTextRequest { Title = "#1042", Text = "Invoice shows the wrong VAT number", Uri = "https://relay.example/1042" });

        Assert.AreEqual("Invoice shows the wrong VAT number\nhttps://relay.example/1042", host.Clipboard.Single());
        Assert.IsTrue(Clipboard.Default.HasText);
    }

    [TestMethod]
    public async Task SharedTextDoesNotTouchTheClipboard()
    {
        var host = new FakeBrowserHost().InstallForTest();
        await Share.Default.RequestAsync(new ShareTextRequest("Hello"));
        Assert.AreEqual("Hello", host.Shares.Single().Text);
        Assert.AreEqual(0, host.Clipboard.Count);
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => Share.Default.RequestAsync(new ShareTextRequest()));
    }

    [TestMethod]
    public async Task WithoutWebShareFilesAreDownloaded()
    {
        var host = new FakeBrowserHost().InstallForTest();
        host.NextShare = ShareOutcome.Unsupported;
        var path = Path.Combine(Path.GetTempPath(), $"ooui-share-{Guid.NewGuid():N}.csv");
        await File.WriteAllTextAsync(path, "a,b");

        await Share.Default.RequestAsync(new ShareFileRequest("Export", new ShareFile(path, "text/csv")));

        var download = host.Downloads.Single();
        Assert.AreEqual(Path.GetFileName(path), download.Name);
        Assert.AreEqual("text/csv", download.ContentType);
    }

    [TestMethod]
    public async Task AClipboardTheAppMayNotReadGivesBackWhatTheAppWrote()
    {
        var host = new FakeBrowserHost().InstallForTest();
        host.ClipboardReadAllowed = false;
        var changed = 0;
        Clipboard.Default.ClipboardContentChanged += (_, _) => changed++;

        await Clipboard.Default.SetTextAsync("#1042");

        Assert.AreEqual("#1042", await Clipboard.Default.GetTextAsync());
        Assert.AreEqual(1, changed);
    }
}

[TestClass]
public sealed class DeviceTests
{
    [TestMethod]
    public void DeviceInfoNamesBrowserAndSystem()
    {
        var host = new FakeBrowserHost().InstallForTest();
        Assert.AreEqual("Chrome on Linux", DeviceInfo.Current.Name);
        Assert.AreEqual("Google", DeviceInfo.Current.Manufacturer);
        Assert.AreEqual("Linux", DeviceInfo.Current.Model);
        Assert.AreEqual(new Version(131, 0, 0, 0), DeviceInfo.Current.Version);
        Assert.AreEqual(DeviceIdiom.Desktop, DeviceInfo.Current.Idiom);
        Assert.AreEqual(DeviceType.Physical, DeviceInfo.Current.DeviceType);

        host.Change(snapshot => snapshot with
        {
            Brands = [("Not)A;Brand", "99"), ("Microsoft Edge", "131"), ("Chromium", "131")],
            Platform = "Windows",
            Automated = true,
        });
        Assert.AreEqual("Edge on Windows", DeviceInfo.Current.Name);
        Assert.AreEqual(DeviceType.Virtual, DeviceInfo.Current.DeviceType);
    }

    [TestMethod]
    public void IdiomComesFromSystemPointerAndScreen()
    {
        const string iPhone = "Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Mobile/15E148 Safari/604.1";
        const string iPadOS = "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Safari/605.1.15";
        const string androidTablet = "Mozilla/5.0 (Linux; Android 14; SM-X710) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";
        Assert.AreEqual(DeviceIdiom.Phone, BrowserDeviceInfo.IdiomOf(new BrowserSnapshot { UserAgent = iPhone, CoarsePointer = true, ScreenWidth = 390, ScreenHeight = 844 }));
        Assert.AreEqual(DeviceIdiom.Tablet, BrowserDeviceInfo.IdiomOf(new BrowserSnapshot { UserAgent = iPadOS, CoarsePointer = true, ScreenWidth = 1024, ScreenHeight = 1366 }));
        Assert.AreEqual(DeviceIdiom.Tablet, BrowserDeviceInfo.IdiomOf(new BrowserSnapshot { UserAgent = androidTablet, CoarsePointer = true, ScreenWidth = 800, ScreenHeight = 1280 }));
        Assert.AreEqual(DeviceIdiom.Phone, BrowserDeviceInfo.IdiomOf(new BrowserSnapshot { Platform = "Android", Mobile = true, ScreenWidth = 412, ScreenHeight = 915 }));
        // A Windows touch screen is still a desktop.
        Assert.AreEqual(DeviceIdiom.Desktop, BrowserDeviceInfo.IdiomOf(new BrowserSnapshot { Platform = "Windows", CoarsePointer = true, ScreenWidth = 960, ScreenHeight = 1440 }));
        Assert.AreEqual(DeviceIdiom.Desktop, BrowserDeviceInfo.IdiomOf(new BrowserSnapshot { ScreenWidth = 390, ScreenHeight = 844 }));
        Assert.AreEqual(DeviceIdiom.Phone, BrowserDeviceInfo.IdiomOf(new BrowserSnapshot { CoarsePointer = true, ScreenWidth = 390, ScreenHeight = 844 }));
    }

    [TestMethod]
    public void DisplayInfoIsInPixelsAndFollowsRotation()
    {
        var host = new FakeBrowserHost().InstallForTest();
        host.Change(snapshot => snapshot with { ScreenWidth = 390, ScreenHeight = 844, Density = 3, Orientation = "portrait-primary" });
        DisplayInfo? reported = null;
        DeviceDisplay.Current.MainDisplayInfoChanged += (_, args) => reported = args.DisplayInfo;

        host.Change(snapshot => snapshot with { ScreenWidth = 844, ScreenHeight = 390, Orientation = "landscape-primary", Angle = 90 });

        var info = DeviceDisplay.Current.MainDisplayInfo;
        Assert.AreEqual(2532, info.Width);
        Assert.AreEqual(3, info.Density);
        Assert.AreEqual(DisplayOrientation.Landscape, info.Orientation);
        Assert.AreEqual(DisplayRotation.Rotation90, info.Rotation);
        Assert.AreEqual(info, reported);

        DeviceDisplay.Current.KeepScreenOn = true;
        Assert.IsTrue(host.WakeLock);
    }

    [TestMethod]
    public void ConnectivityReportsGoingOffline()
    {
        var host = new FakeBrowserHost().InstallForTest();
        Assert.AreEqual(NetworkAccess.Internet, Connectivity.Current.NetworkAccess);
        NetworkAccess? reported = null;
        Connectivity.Current.ConnectivityChanged += (_, args) => reported = args.NetworkAccess;

        host.Change(snapshot => snapshot with { Online = false });

        Assert.AreEqual(NetworkAccess.None, reported);
        Assert.AreEqual(0, Connectivity.Current.ConnectionProfiles.Count());
    }

    [TestMethod]
    public void SnapshotsParseWhatTheScriptSends()
    {
        var snapshot = BrowserSnapshot.Parse("""
            {"userAgent":"UA","vendor":"Google Inc.","platform":"Android","mobile":true,
             "brands":[{"brand":"Google Chrome","version":"131"}],"language":"de-DE","online":false,
             "connection":"cellular","screenWidth":412,"screenHeight":915,"density":2.625,
             "orientation":"portrait-primary","angle":0,"dark":true,"coarsePointer":true,"webdriver":false,
             "direction":"rtl","href":"https://praeclarum.github.io/Ooui/relay/","title":"Relay"}
            """);
        Assert.AreEqual("Android", snapshot.Platform);
        Assert.IsTrue(snapshot.Mobile);
        Assert.AreEqual(("Google Chrome", "131"), snapshot.Brands.Single());
        Assert.IsFalse(snapshot.Online);
        Assert.AreEqual(2.625, snapshot.Density);
        Assert.IsTrue(snapshot.Dark);
        Assert.AreEqual("rtl", snapshot.Direction);
    }
}

[TestClass]
public sealed class AppAndFileSystemTests
{
    [TestMethod]
    public void AppInfoComesFromTheEntryAssemblyAndThePage()
    {
        var host = new FakeBrowserHost();
        host.Change(snapshot => snapshot with { Title = "Relay · Service desk", Direction = "rtl" });
        var info = new BrowserAppInfo(host, typeof(AppAndFileSystemTests).Assembly);

        Assert.AreEqual("Ooui.Maui.Essentials.Tests", info.PackageName);
        Assert.AreEqual("Relay · Service desk", info.Name);
        Assert.AreEqual(LayoutDirection.RightToLeft, info.RequestedLayoutDirection);
        Assert.AreEqual(AppPackagingModel.Unpackaged, info.PackagingModel);
    }

    [TestMethod]
    public async Task PackageFilesComeFromTheSite()
    {
        var host = new FakeBrowserHost().InstallForTest();
        host.Site["data/agents%20list.json"] = Encoding.UTF8.GetBytes("[]");

        Assert.IsTrue(await FileSystem.Current.AppPackageFileExistsAsync("data/agents list.json"));
        using var stream = await FileSystem.Current.OpenAppPackageFileAsync("data/agents list.json");
        Assert.AreEqual(2, stream.Length);
        await Assert.ThrowsExactlyAsync<FileNotFoundException>(() => FileSystem.Current.OpenAppPackageFileAsync("missing.json"));
        Assert.IsTrue(Directory.Exists(FileSystem.Current.CacheDirectory));
        Assert.IsTrue(Directory.Exists(FileSystem.Current.AppDataDirectory));
    }
}

static class FakeBrowserHostExtensions
{
    /// <summary>Installs the fake as MAUI's Essentials, as UseOouiEssentials does with the real page.</summary>
    public static FakeBrowserHost InstallForTest(this FakeBrowserHost host)
    {
        BrowserEssentials.Install(host, typeof(FakeBrowserHostExtensions).Assembly);
        return host;
    }
}
