# Ooui.Maui.Essentials

.NET MAUI Essentials for [Ooui.Maui](https://github.com/praeclarum/Ooui) apps that run in the browser on WebAssembly.

```csharp
var builder = MauiApp.CreateBuilder();
builder.UseMauiApp<App>();
builder.UseOoui();
builder.UseOouiEssentials();
```

After that the usual MAUI calls work in the browser, both the static ones (`FilePicker.PickAsync()`,
`Preferences.Get(...)`, `Clipboard.SetTextAsync(...)`) and the interfaces from dependency injection (`IFilePicker`, …).

| Essentials | In the browser |
|---|---|
| FilePicker, MediaPicker | The browser's file dialog (`<input type=file>`); capture opens the camera on phones |
| Preferences | `localStorage`, per app |
| Clipboard | Async Clipboard API |
| Launcher, Browser | Web links in a new tab, `mailto:`/`tel:`/`sms:` to the system's app; files in a new tab |
| Share | Web Share API; without it text goes to the clipboard and files are downloaded |
| Email, Sms, PhoneDialer | `mailto:`, `sms:`, `tel:` links |
| Connectivity | `navigator.onLine` and the Network Information API |
| DeviceInfo | Browser and operating system; idiom from the pointer and screen; platform `OouiDevicePlatform.Browser` |
| DeviceDisplay | `screen`, `devicePixelRatio`, screen orientation; KeepScreenOn with the Screen Wake Lock API |
| AppInfo | Name and version of the app; the theme follows `prefers-color-scheme` |
| FileSystem | Cache and app data folders in memory; app package files are fetched from the site (wwwroot) |

Things to know:

- **Reading picked files:** MAUI's `FileResult.OpenReadAsync()` is only implemented in its platform builds.
  Use `await file.OpenReadStreamAsync()` from this package; it works in the browser and calls `OpenReadAsync`
  everywhere else.
- **User gestures:** browsers open file dialogs, write to the clipboard and share only right after a click or a key
  press. Call those APIs straight from the command or Clicked handler.
- **File types:** MAUI's predefined types (`FilePickerFileType.Images`, `PickOptions.Images`) throw outside its
  platform builds. Your own `FilePickerFileType` works: values listed for `OouiDevicePlatform.Browser` win, otherwise
  the extensions and MIME types of the other platforms are used. Or say exactly what the browser gets:
  `var options = OperatingSystem.IsBrowser() ? new BrowserPickOptions(".pdf") : new PickOptions { FileTypes = pdf };`
- `new ShareFile(fileBase)` and `new FileResult(fileBase)` throw for the same reason; pass a path and a content type.
- Picked files and the FileSystem folders live in memory and are gone after a reload. Use Preferences for what must last.
- Only WebAssembly is supported. In an Ooui server app `UseOouiEssentials` changes nothing.
