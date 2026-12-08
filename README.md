# Ooui Web Framework <img src="https://raw.githubusercontent.com/praeclarum/Ooui/master/Documentation/Icon.png" height="32"> 

[![Build Status](https://github.com/praeclarum/Ooui/actions/workflows/build.yml/badge.svg)](https://github.com/praeclarum/Ooui/actions/workflows/build.yml)

| Version | Package | Description |
| ------- | ------- | ----------- |
| [![NuGet Package](https://img.shields.io/nuget/v/Ooui.svg)](https://www.nuget.org/packages/Ooui) | [Ooui](https://www.nuget.org/packages/Ooui) | Core library with HTML elements and a server |
| [![NuGet Package](https://img.shields.io/nuget/v/Ooui.AspNetCore.svg)](https://www.nuget.org/packages/Ooui.AspNetCore) | [Ooui.AspNetCore](https://www.nuget.org/packages/Ooui.AspNetCore) | Integration with ASP.NET Core (`net11.0` in this fork) |
| [![NuGet Package](https://img.shields.io/nuget/v/Ooui.Forms.svg)](https://www.nuget.org/packages/Ooui.Forms) | [Ooui.Forms](https://www.nuget.org/packages/Ooui.Forms) | Xamarin.Forms backend using Ooui ([Status](Documentation/OouiFormsStatus.md)) |
| `Ooui.Maui` (experimental, source only) | [Ooui.Maui](Ooui.Maui/Ooui.Maui.csproj) | Experimental .NET MAUI 11 browser backend |
| `BrowserWasm` (sample, source only) | [BrowserWasm](PlatformSamples/BrowserWasm/BrowserWasm.csproj) | Runs Ooui completely in the browser on `browser-wasm` (replaces the retired `Ooui.Wasm`) |
| `BrowserWasmMaui` (sample, source only) | [BrowserWasmMaui](PlatformSamples/BrowserWasmMaui/BrowserWasmMaui.csproj) | Runs `Ooui.Maui` – a real MAUI 11 app – inside the browser on `browser-wasm` |
| `Aurora` (sample, source only) | [Aurora.Ooui.Wasm](PlatformSamples/Aurora/Aurora.Ooui.Wasm/Aurora.Ooui.Wasm.csproj) | The design showcase: an editorial travel journal split into Models, Services, ViewModels and MAUI, hosted on `browser-wasm` |
| `Relay` (sample, source only) | [Relay.Ooui.Wasm](PlatformSamples/Relay/Relay.Ooui.Wasm/Relay.Ooui.Wasm.csproj) | The business app: a service desk with tabs, grouped lists, bulk actions, dialogs, validated forms and a dark theme, hosted on `browser-wasm` |
| `AspNetCoreMauiWasm` (sample, source only) | [AspNetCoreMauiWasm](PlatformSamples/AspNetCoreMauiWasm/AspNetCoreMauiWasm.csproj) | Serves one MAUI page twice: rendered by Kestrel at `/` and as a WebAssembly bundle at `/wasm` |

Ooui (pronounced *weee!*) is a small cross-platform UI library for .NET that uses web technologies.

It presents a classic object-oriented UI API that controls a dumb browser. With Ooui, you get the full power of your favorite .NET programming language *plus* the ability to interact with your app using any device.


## Try it Online

Head on over to [http://ooui.mecha.parts](http://ooui.mecha.parts) to tryout the samples.

There is also a pure browser build: `PlatformSamples/BrowserWasm` compiles the Ooui page into WebAssembly, so the UI runs in the tab without any server. See [Browser WebAssembly](#browser-webassembly) below.

The WebAssembly samples are also published to GitHub Pages on every push: [agredo.github.io/Ooui](https://agredo.github.io/Ooui/). See [The samples on GitHub Pages](#the-samples-on-github-pages).


## Try the Samples Locally

```bash
git clone git@github.com:praeclarum/Ooui.git
cd Ooui

dotnet run --project Samples/Samples.csproj
```

This will open the default starting page for the Samples. Now point your browser at [http://localhost:8080/shared-button](http://localhost:8080/shared-button)

You should see a button that tracks the number of times it was clicked. The source code for that button is shown in the example below.


## Building and testing this branch

Everything in the solution targets .NET 11 and builds warning-free:

```bash
dotnet build Ooui.sln
dotnet test Ooui.sln
```


## Browser WebAssembly

`PlatformSamples/BrowserWasm` runs a complete Ooui session inside the browser on `net11.0`/`browser-wasm`. It replaces the old `Ooui.Wasm` packaging, which depended on the retired mono-wasm SDK and a `mono/linker` submodule. Messages leave the .NET side through `Ooui\WebAssemblyRuntime.cs` and arrive in the page as `globalThis.oouiWasm.receiveMessages`, so the same Ooui element tree and message protocol run server-hosted or in the tab.

```bash
dotnet publish PlatformSamples/BrowserWasm/BrowserWasm.csproj -c Release
cd PlatformSamples/BrowserWasm/bin/Release/net11.0/browser-wasm/publish
python -m http.server 8095 --bind 127.0.0.1
```

Open <http://localhost:8095/>. Publish output cannot be opened via `file://`, because the runtime loads its assemblies with `fetch`.

The build generates `wasm-boot.json` next to the runtime assets: .NET 11 no longer emits a boot manifest for plain Wasm apps, so the resource list (`dotnet.native.wasm`, `dotnet.native.js`, `dotnet.runtime.js`, ICU data and the application assemblies) is written from the publish output and handed to `dotnet.withConfig` in `wwwroot/main.js`. The `PruneWasmPublishOutput` target drops the native build inputs (`.a`, `.c`, `.h`, maps and symbols) that the runtime pack copies to `publish`.

### MAUI in the browser

`PlatformSamples/BrowserWasmMaui` runs a real MAUI 11 application inside the tab: the same `MauiApp`, pages and handlers that the server samples use, executing on `browser-wasm` with the DOM as the platform view.

```bash
dotnet publish PlatformSamples/BrowserWasmMaui/BrowserWasmMaui.csproj -c Release
cd PlatformSamples/BrowserWasmMaui/bin/Release/net11.0/browser-wasm/publish
python -m http.server 8097 --bind 127.0.0.1
```

Startup mirrors the server version. `Main` builds the app, calls `app.Publish("/")` and returns; there is no `Thread.Sleep(Timeout.Infinite)`, because the .NET runtime keeps running after `runMain` resolves and the page drives it through `globalThis.oouiWasm`.

The browser runtime is single-threaded, so `OouiDispatcher` checks `RuntimeFeature.IsMultithreadingSupported` and executes work inline instead of starting a dispatcher thread. On a server nothing changes; under Wasm this check is the difference between a running page and `PlatformNotSupportedException`.


## .NET MAUI 11 (experimental)

The `Ooui.Maui` project hosts a MAUI view hierarchy on the server and renders it with Ooui elements. It uses native MAUI 11 handlers rather than the retired Compatibility renderers. Add project references to `Ooui` and `Ooui.Maui`, enable `UseMaui`, and target `net11.0`.

```csharp
using Microsoft.Maui.Controls.Hosting;
using Microsoft.Maui.Hosting;
using Ooui.Maui;

var app = MauiApp.CreateBuilder()
    .UseMauiApp<App>()
    .UseOoui()
    .Build();

app.Publish();
Thread.Sleep(Timeout.Infinite);
```

Run the included interactive showcase and open <http://localhost:8080/>. The main screen is a MAUI `ContentPage` in [`PlatformSamples/ConsoleNet11/MainPage.xaml`](PlatformSamples/ConsoleNet11/MainPage.xaml) hosted in a `NavigationPage` — layouts, styles, bindings and the `<local:PercentageConverter>` resource are XAML, the code-behind only holds the click handlers. It demonstrates data binding, validation and focus, form editing and reset, save/busy feedback, activity filtering, scrolling, responsive cards, and independent browser sessions. The "Open details" button pushes [`Pages/DetailsPage.xaml`](PlatformSamples/ConsoleNet11/Pages/DetailsPage.xaml), which keeps the browser history in sync with the server-side navigation stack.

```bash
dotnet run --project PlatformSamples/ConsoleNet11/ConsoleNet11.csproj
```

Each WebSocket connection creates its own window and view hierarchy. Closing the connection disconnects the handlers and destroys that window. Shared application services are still shared, so per-user state belongs in the window or page rather than in singleton services.

### Current control support

| Area | Controls and behavior |
| ---- | --------------------- |
| Pages and layout | `ContentPage`, `ContentView`, vertical/horizontal stacks, `Grid` (automatic and explicit placement), `FlexLayout`, `ScrollView`, `Border`, `BoxView` |
| Navigation | `NavigationPage` with a back button and title bar (`PushAsync`, `PopAsync`, `PopToRootAsync`, `BarBackgroundColor`, `BarTextColor`, `HasNavigationBar`), `TabbedPage` with a tab bar and switchable pages |
| Shell | `Shell` with `FlyoutItem`/`TabBar`/`Tab`/`ShellContent` (including `FlyoutDisplayOptions.AsMultipleItems`, `MenuItem`s, `FlyoutHeader`/`FlyoutFooter`), a flyout that is a sidebar from 1008 px and a drawer behind a menu button below (`FlyoutBehavior`, `FlyoutIsPresented`, `FlyoutWidth`, Escape and backdrop close it), a bottom tab bar per item (at the bottom of narrow windows) and top tabs per section, the navigation bar with back button, `Title`, `TitleView`, `ToolbarItems` and `NavBarIsVisible`, the Shell appearance colors (`BackgroundColor`, `ForegroundColor`, `TitleColor`, `TabBar…`, `FlyoutBackgroundColor`) as CSS variables, and routing: `Routing.RegisterRoute`, `GoToAsync` with relative and absolute routes, `..`, query parameters (`IQueryAttributable`, `QueryProperty`) and per-section stacks. The route is the URL hash (`#//desk/inbox/ticket?number=1042`), so the browser back button, bookmarks and reloads are deep links |
| FlyoutPage | `Flyout` and `Detail` side by side when MAUI's `ShouldShowSplitMode` says so (`FlyoutLayoutBehavior`, the window width), otherwise a drawer with a menu button — in the page's own bar or in the bar of a `NavigationPage` detail; `IsPresented` opens and closes it |
| Carousel, swipe and drawing | `CarouselView` as a scroll-snap strip (`ItemTemplate`, `Position`, `CurrentItem`, `PeekAreaInsets`, `ItemSpacing`, `IsSwipeEnabled`, `Loop` for the arrow keys, `ScrollTo`, mouse drag), `IndicatorView` (dots or `IndicatorTemplate`, `IndicatorSize`, colors, `MaximumVisible`, `HideSingle`; a dot is a tab that moves the carousel); `SwipeView` with left/right/top/bottom `SwipeItems` (`Reveal` and `Execute` modes, `SwipeBehaviorOnInvoked`, `Threshold`, `Open`/`Close`, swipe events, `SwipeItemView`) driven by touch, pen or mouse and by the arrow keys; `GraphicsView` with any `IDrawable`: the `ICanvas` calls (paths, arcs, rounded shapes, text, gradients, shadows, dashes, clips, transforms) are recorded on the server and replayed on a `<canvas>` at the screen's pixel ratio, redrawn on resize and `Invalidate()`, with `StartInteraction`/`DragInteraction`/`EndInteraction` and hover |
| Forms | `Entry`, `Editor`, `CheckBox`, `RadioButton`, `Switch`, `Slider`, `Stepper`, `Picker`, `DatePicker`, `TimePicker`, `SearchBar` |
| Display and feedback | `Label`, `Button`, `ImageButton`, `Image`, `ProgressBar`, `ActivityIndicator`, focus requests |
| Collections | `CollectionView` with `ItemsSource` (including `INotifyCollectionChanged`), `ItemTemplate`, `EmptyView`/`EmptyViewTemplate`, header and footer, grouping (`IsGrouped` with group header and footer templates), single/multiple selection, vertical/horizontal/grid `ItemsLayout` with `ItemSpacing`, scroll events and `ScrollTo`; `RefreshView` with a browser refresh bar; deprecated `ListView` with `ViewCell`/`TextCell`, `ItemTapped`, selection and separators |
| Brushes and shadows | `Background` accepts any MAUI brush: a solid paint becomes `background-color`, `LinearGradientBrush` and `RadialGradientBrush` become CSS gradients with their stops, offsets, direction and center (also on `BoxView.Fill`), and `Shadow` becomes `box-shadow` with the brush color, `Opacity`, `Radius` and `Offset` |
| Layout and alignment | `Margin` writes `margin-*`; `HorizontalOptions`/`VerticalOptions` write `justify-self`/`align-self` in a `Grid` and `align-self` in a stack, where the stack's own orientation decides which of the two applies; the single child of a `ContentView`, `Border` or `ContentPage` fills it unless its options say otherwise; star tracks become `minmax(0, Nfr)`, so an image cannot push a column wider than its share, and a `Grid` without `ColumnDefinitions` has one star column as in MAUI |
| Fonts, icons and semantics | `ConfigureFonts` works: every registered font becomes an `@font-face` rule whose family is its alias, loaded from `OouiOptions.FontsPath` (`fonts/` relative to the page); variable fonts can declare their weight range in `OouiOptions.VariableFontWeights`. `Button.ImageSource` shows a `FontImageSource` glyph (or an image) beside the text as `ContentLayout` places it, so icon fonts work in buttons and labels. `SemanticProperties.HeadingLevel` becomes `role="heading"` with `aria-level`, `Description` becomes `aria-label` (`alt` on images, which are decorative with an empty `alt` otherwise) and `Hint` becomes `aria-description`. An `Entry`, `Editor` or `SearchBar` with a `Background` drops the browser's input frame; `Stepper` is a pair of − and + buttons |
| Gestures and dialogs | `TapGestureRecognizer` (click, double click, secondary button) and `PointerGestureRecognizer` (enter, exit, press, release, and moves when a `PointerMovedCommand` is set) work through MAUI's public `SendTapped`/`SendPointer…`; a tappable element that is not a control becomes keyboard reachable (`role="button"`, `tabindex="0"`, Enter and Space). Every session gives its window a `WindowHandler`, and `DisplayAlertAsync`, `DisplayActionSheetAsync` and `DisplayPromptAsync` render as modal HTML dialogs (`OouiDialogs`, the public `IAlertManagerSubscription`) that follow the app theme and cancel on Escape. `TabbedPage` tabs show their `IconImageSource` |
| Themes | `AppThemeBinding` and `Application.UserAppTheme` switch colors as on the other platforms, and the session's `color-scheme` follows `RequestedTheme`, so native radios, selects and date inputs match a dark theme. Without Essentials the browser's own preference (`prefers-color-scheme`) is not reported to MAUI and `PlatformAppTheme` stays `Unspecified`, which MAUI treats as light; with `UseOouiEssentials()` it follows the browser |
| Window and visual states | The browser viewport is the MAUI window: its size arrives at session start and after every resize through `IWindow.FrameChanged`, so `Window.Width`, `Window.SizeChanged` and `AdaptiveTrigger` work and responsive layouts are written as visual states in XAML. `PointerOver`, `Pressed` (buttons), `Focused` and `Unfocused` states follow the mouse and the browser focus; listeners are only attached to views whose visual state groups use them |

An overlay only stays an overlay when its children name the same cell: `Grid.Row="0" Grid.Column="0"` on the image, the scrim and the caption. Without an explicit position `GridHandler` places them automatically, one per row — that is how a two-line hero turned into a three-row column before Aurora was fixed.

Common text, font, color, sizing, padding, margin, alignment, transformation, interaction, and enabled/visibility properties are mapped by the browser handlers. Browser edits update MAUI properties and bindings, while server-side changes update live DOM form values.

Form controls also carry the browser affordances that MAUI exposes: `Keyboard` selects the input type and `inputmode` (numeric keyboards get `inputmode="decimal"` and stay `type="text"`, so no spinner or rejected text), `IsSpellCheckEnabled` writes `spellcheck`, `MaxLength` writes `maxlength` (cleared for MAUI's unlimited default), and `ReturnType` writes `enterkeyhint` and raises `Completed` on Enter. A `DatePicker` or `TimePicker` with a custom `Format` keeps the native input — it stays responsible for the picker, the value and the browser form submission — but hides it under the formatted text, so `Format="dd.MM.yyyy"` or `Format="HH:mm"` shows through. Visual states work as well: a `VisualStateManager` group named `Valid`/`Invalid` (as used by the `CommunityToolkit.Maui` validation behaviors in the sample) repaints the mapped colors.

A `NavigationPage` keeps the browser history in sync with its server-side navigation stack. Pushing a page writes a hash built from the page names (`#/main/details`) through `window.location.hash`, so the browser back button pops the page; in-app back buttons and `PopAsync` rewrite the hash without adding a history entry. The stack itself always lives on the server — the hash is a mirror, not the source of truth, and deep links to a page that is not on the current stack are ignored.

### Essentials in the browser

MAUI Essentials (`FilePicker`, `Preferences`, `Clipboard`, …) throw in the non-platform build of MAUI that Ooui runs on. The separate package **`Ooui.Maui.Essentials`** implements them with browser APIs for WebAssembly apps; one line turns them on, and both the static entry points and the interfaces in dependency injection use them:

```csharp
builder.UseOoui();
builder.UseOouiEssentials();
```

| Essentials | In the browser |
| --- | --- |
| `FilePicker`, `MediaPicker` | the browser's file dialog; capture opens the camera on phones |
| `Preferences` | `localStorage`, per app |
| `Clipboard` | the async Clipboard API |
| `Launcher`, `Browser`, `Email`, `Sms`, `PhoneDialer` | web links in a new tab; `mailto:`, `tel:` and `sms:` go to the system's app |
| `Share` | the Web Share API; without it text goes to the clipboard and files are downloaded |
| `Connectivity` | `navigator.onLine` and the Network Information API |
| `DeviceInfo`, `DeviceDisplay`, `AppInfo` | browser and system, screen and orientation, app name and version; the app theme follows `prefers-color-scheme` |
| `FileSystem` | cache and app data folders in memory; app package files are fetched from the site |

Three MAUI limits show through: `FileResult.OpenReadAsync()` exists only in MAUI's platform builds, so picked files are read with `OpenReadStreamAsync()` from the package (it calls `OpenReadAsync` on the other platforms); MAUI's predefined file types (`PickOptions.Images`) throw outside those builds, so use your own `FilePickerFileType` or `new BrowserPickOptions(".pdf", "image/*")`; and file dialogs, clipboard writes and sharing need a click, so call them straight from the command. Details are in [`Ooui.Maui.Essentials/README.md`](Ooui.Maui.Essentials/README.md).

### Limitations

This remains an experimental browser backend, **not a complete MAUI web platform**. Localization infrastructure is not implemented, and accessibility covers `SemanticProperties` only. Only `Shell` turns the URL into a deep link; a `NavigationPage` or `TabbedPage` mirrors its stack in the hash, but bookmarks and reloads start at its root page. `PushModalAsync` is not rendered, and `SwipeGestureRecognizer`, `PanGestureRecognizer` and `PinchGestureRecognizer` are not supported (tap and pointer gestures, `SwipeView` and `CarouselView` swipes are). `GraphicsView` cannot draw images yet (`DrawImage` is ignored) and measures text with an estimate. Layout uses browser CSS rather than complete MAUI text measurement and native layout semantics. `CollectionView` and `CarouselView` render every item at once (no virtualization), and drag-and-drop reordering is not supported. `RefreshView` draws its own refresh button instead of a pull gesture, and a change inside a group re-renders the whole grouped list. `Image` currently supports URL and file-name sources, a custom `DatePicker`/`TimePicker` `Format` changes only the resting text (the open browser picker still follows the browser locale), a gradient `Stroke` is reduced to its start color because a CSS border carries one color, and `Image` cannot show a `FontImageSource` (buttons can). The built-in server hosts application logic and per-session state on the server; it is not a client-side MAUI runtime. Production deployment, authentication, reconnect behavior, and scale-out require additional application design and validation.

Run the focused handler and session tests with:

```bash
dotnet test Ooui.Maui.Tests/Ooui.Maui.Tests.csproj
```


## ASP.NET Core (net11.0)

`Ooui.AspNetCore` hosts Ooui elements inside your own ASP.NET Core app instead of the built-in server. On this branch it targets `net11.0` and uses a `Microsoft.AspNetCore.App` framework reference instead of the retired `Microsoft.AspNetCore.Mvc` 2.2 / `Microsoft.AspNetCore.WebSockets` 2.2 packages.

```csharp
var builder = WebApplication.CreateBuilder (args);
builder.Services.AddControllers ();
var app = builder.Build ();

app.UseOoui ();     // serves /ooui.js and /ooui.ws, disables the built-in server
app.MapControllers ();
app.Run ();
```

Any action can then return an Ooui element. `ElementResult` starts a pending session, renders the initial HTML, and upgrades the matching web socket request:

```csharp
public class CounterController : Controller
{
    public IActionResult Index ()
    {
        var count = 0;
        var label = new Label { Text = "0" };
        var button = new Button { Text = "Increase" };
        button.Click += (s, e) => label.Text = (++count).ToString ();

        var div = new Div ();
        div.AppendChild (label);
        div.AppendChild (button);
        return new ElementResult (div, title: "Counter");
    }
}
```

`UseOoui()` sets `UI.ServerEnabled = false`, so Kestrel is the only listener. Because `ElementResult` accepts any `Ooui.Element`, it also works with elements produced by `Ooui.Maui` — a MAUI page renders through `page.ToOouiElement (mauiContext)` and keeps live web socket updates.

The sample runs on `net11.0`:

```bash
dotnet run --project PlatformSamples/AspNetCoreMvc/AspNetCoreMvc.csproj --urls http://localhost:8099
```

Then open <http://localhost:8099/Samples/Clicker>. Note that this sample still uses its original Xamarin.Forms pages alongside plain Ooui elements.

### MAUI pages in ASP.NET Core

`PlatformSamples/AspNetCoreMaui` goes the other way round: it hosts `Microsoft.Maui.Controls` pages, renders them with `Ooui.Maui`, and serves them from Kestrel. Every request creates one MAUI page, so pages are cheap and rebuildable — the numbers and drafts a visitor expects to keep live in a per browser session (see below).

```bash
dotnet run --project PlatformSamples/AspNetCoreMaui/AspNetCoreMaui.csproj   # http://localhost:8090
```

| Route | Page | Shows |
| --- | --- | --- |
| `/` | `Pages/OverviewPage.xaml` | `Border` hero, session counters, cards for the other pages |
| `/counter` | `Pages/CounterPage.xaml` | `Label` + `Button` round trip, per browser state |
| `/form` | `Pages/FormPage.xaml` | `Entry`, `Editor`, `Picker`, `DatePicker`, `TimePicker`, `Slider`, `Switch`, `CheckBox`, a custom `Format` on both pickers and a `CommunityToolkit.Maui` `EmailValidationBehavior` that drives `IsValid`, the `Valid`/`Invalid` visual states and the submit button |
| `/people` | `Pages/PeoplePage.xaml` | two `CollectionView`s: a flat one with a XAML `DataTemplate`, selection, add and remove, and a grouped one (`IsGrouped`, group header template, list header and footer) |
| `/controls` | `Pages/ControlsPage.xaml` | `ProgressBar`, `ActivityIndicator`, `BoxView`, `SearchBar`, `Stepper`, `RadioButton`, `ImageButton`, `Image`, nested stack layouts |
| `/reset` | | clears the session and redirects to `/` |

Every page is a normal MAUI `ContentPage` written in XAML with a code-behind, plus one `Theme.xaml` that holds the colours and styles through `MergedDictionaries`. Nothing in `Pages/` knows about HTML, Ooui or the browser — the controller is the only place that turns a page into a response.

The wiring is two lines of setup plus a controller action:

```csharp
var maui = MauiApp.CreateBuilder ()
    .UseMauiApp<App> ()
    .UseOoui ()                     // MAUI handlers + dispatcher
    .Build ();

builder.Services.AddSingleton<IMauiContext> (new MauiContext (maui.Services));
builder.Services.AddOouiUserSessions ();

SiteState BrowserState => HttpContext.GetOouiUserSession ()
    .GetOrAdd (SiteState.Key, () => new SiteState ());

public IActionResult Index () =>
    new ElementResult (new Pages.OverviewPage (BrowserState, HttpContext.GetOouiUserSession ()).ToOouiElement (mauiContext), title: "Ooui + MAUI");
```

Registering the context **as `IMauiContext`** is what lets the ASP.NET Core container resolve it in the controller. `Shell`, `FlyoutPage`, `ListView`, `WebView` and gestures are not supported yet, and this per-request style of serving a page does not use the interactive navigation handlers, so the sample sticks to plain `ContentPage` roots with `CollectionView` for lists.

### Multiple pages and session state

Every request builds a fresh MAUI page, so nothing survives on the element tree. State that has to outlive a page belongs to the browser instead, which is what `OouiUserSessions` provides:

```csharp
builder.Services.AddOouiUserSessions (o => {
    o.CookieName = "ooui.sid";                     // default
    o.IdleTimeout = TimeSpan.FromMinutes (30);     // default
});

app.UseOoui ();
app.UseOouiUserSessions ();   // sets and reads the session cookie
```

`UseOouiUserSessions` gives each browser a cookie (`HttpOnly`, `SameSite=Lax`, `Secure` on HTTPS) and puts the matching session into `HttpContext.Items`, so any action can reach it:

```csharp
public IActionResult Counter ()
{
    var session = HttpContext.GetOouiUserSession ();
    var state = session.GetOrAdd (SiteState.Key, () => new SiteState ());   // one instance per browser

    var label = new Label { Text = state.Count.ToString () };
    var button = new Button { Text = "Increase" };
    button.Click += (s, e) => {
        state.Count++;
        label.Text = state.Count.ToString ();
    };

    return new ElementResult (Page (label, button), title: "Counter",
        bodyHeaderHtml: DemoStyles.Navigation (Request.Path));
}
```

Because the state is per browser, deep links, reloads and the back button all show the same page again; a second browser is a second session. The sample calls `session.Clear()` from `/reset` and redirects back to `/`; the browser keeps its cookie and its session id, only the stored values are gone.

`ElementResult.BodyHeaderHtml` renders page chrome for this response only — the sample uses it to mark the current route with `aria-current="page"` instead of the application wide `UI.BodyHeaderHtml`.

Two limits are worth knowing: the store lives in the memory of one process, so scaling out needs sticky sessions or a distributed implementation of the store, and disposed values are only released by the idle sweep (every `SweepInterval`, default one minute). Values that arrive from the server are also part of the initial HTML (`<input value="…">`, textarea content), so a reload never flashes an empty form while the web socket connects.

### One host, both rendering paths

`PlatformSamples/AspNetCoreMauiWasm` answers what the two previous samples only hint at: the *same* MAUI page is served by Kestrel and shipped to the browser as WebAssembly, so a visitor can switch between the two renderings of one class.

| Route | Rendered by |
| --- | --- |
| `/` | Kestrel: `page.ToOouiElement (mauiContext)` inside an `ElementResult`, updated over `/ooui.ws` |
| `/wasm/` | WebAssembly: `BrowserWasmMaui`'s published bundle, driving the DOM in the tab |

The page itself lives in `PlatformSamples/MauiDemoUi` — a plain `net11.0`/`UseMaui` library with no Ooui and no host reference. Both hosts project-reference it and only pass a `renderMode` string, which the page shows in its badge. Everything else is identical, which is the point: no HTML, no JavaScript, no per-host view code.

The page is written in **XAML** (`MauiDemoUi/DemoPage.xaml` plus a code-behind for the handlers), so the input format is XAML, the view objects are MAUI controls, and the output is HTML — once produced by Kestrel, once by WebAssembly. Any XAML page whose controls have an `Ooui.Maui` handler works the same way; the controls used here are `Label`, `Button`, `Entry`, `Switch`, `Slider`, `CheckBox`, `Border`, `ScrollView`, `CollectionView` and the stack layouts.

### MVVM with the Community Toolkit

`MauiDemoUi/Mvvm` is a task list built the way a normal MAUI app is built: a view model, an item view model and a `ContentView` that binds to them. Nothing in it references Ooui, HTML or a host, and the same code runs on both rendering paths.

```
Mvvm/TasksViewModel.cs      ObservableObject, [ObservableProperty], [RelayCommand]
Mvvm/TaskItemViewModel.cs   one item, its own [NotifyPropertyChangedFor] and RemoveCommand
Mvvm/TasksView.xaml         ContentView, x:DataType, CollectionView with a XAML DataTemplate
Mvvm/TasksView.xaml.cs      InitializeComponent () and BindingContext = new TasksViewModel ()
```

```csharp
public partial class TasksViewModel : ObservableObject
{
    public ObservableCollection<TaskItemViewModel> Tasks { get; } = new (…);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor (nameof (AddTaskCommand))]
    string newTaskTitle = "";

    bool CanAddTask () => !string.IsNullOrWhiteSpace (NewTaskTitle);

    [RelayCommand (CanExecute = nameof (CanAddTask))]
    void AddTask () { … }
}
```

What the browser proves is that the toolkit needs nothing special: `TextChanged` from `EntryHandler` updates `NewTaskTitle` through a two-way binding, `[NotifyCanExecuteChangedFor]` re-evaluates `CanAddTask`, and the `Button` comes back `disabled` (the `MapIsEnabled` handler sets the `disabled` attribute). `[RelayCommand]` buttons inside a `DataTemplate` run the item's own `RemoveCommand`, so no `RelativeSource` binding is needed, and `[ObservableProperty]` on the item's `IsDone` refreshes a computed `State` and the summary label above the list.

One XAML detail is worth knowing: `TasksView` declares its colours and styles in its own `<ContentView.Resources>` instead of inheriting them from `DemoPage`. A `ContentView` is parsed before it is attached to a page, so `StaticResource` lookups against the page dictionary would fail. When the same view is reused across pages, keeping its resources self-contained is the safe form.

```bash
# the bundle first, because no build of the host can produce it (it needs a Wasm runtime identifier)
dotnet publish PlatformSamples/BrowserWasmMaui/BrowserWasmMaui.csproj -c Release
dotnet run --project PlatformSamples/AspNetCoreMauiWasm/AspNetCoreMauiWasm.csproj   # http://localhost:8098
```

The host serves the folder through a `PhysicalFileProvider` (`UseDefaultFiles` + `UseStaticFiles` with `RequestPath = "/wasm"`), so nothing is copied or duplicated. `WasmBundle.Find` looks for it in this order: the `Ooui:WasmBundle` configuration value or the `OOUI_WASM_BUNDLE` environment variable, then `wwwroot/wasm` and `wasm` next to the host, then the publish output of `BrowserWasmMaui` — searching the content root and the assembly folder and their parents, because `dotnet run --project` and a published host disagree about the working directory. Without a bundle the process still starts and `/wasm` answers with a short page that contains the publish command.

Three details are easy to get wrong when serving a Wasm bundle from Kestrel:

- `.dll` and `.dat` have no media type, so the static file middleware would answer `404` for them. The sample registers them as `application/octet-stream` on a `FileExtensionContentTypeProvider`.
- `/wasm` must redirect to `/wasm/` explicitly: the bundle references its files relatively. Do that in middleware rather than in a `MapGet ("/wasm", …)` endpoint, because routing also matches the trailing-slash URL and would redirect it to itself.
- Both paths share `UI.HeadHtml`, so the same dark card style applies whether the page came from Kestrel or from the tab.


## Aurora &mdash; the design showcase

`PlatformSamples/Aurora` exists to answer a visual question: how good can a MAUI page look when Ooui renders it into the DOM? It is a small editorial travel journal &mdash; six journeys, a search, category filters, a detail page with an itinerary and a traveller count, and a saved-places list &mdash; built the way a real app is built and split the way a real solution is split.

| Project | Contains |
| --- | --- |
| `Aurora.Models` | `Destination`, `Experience`, `ItineraryDay`, `TripPlan`, `DestinationFilter` &mdash; records only, no packages |
| `Aurora.Services` | `IDestinationService`, `IFavoritesService`, `ITripService`, `IAuroraNavigator` and their implementations, plus `AddAuroraServices` |
| `Aurora.ViewModels` | `ExploreViewModel`, `DestinationDetailViewModel`, `FavoritesViewModel`, `DestinationCardViewModel` &mdash; Community Toolkit MVVM only, no MAUI reference |
| `Aurora.Maui` | `App`, the three XAML pages, `DestinationCard`, `AuroraStyles`, the `AuroraNavigator` and `AddAuroraApp` |
| `Aurora.Ooui.Wasm` | the `browser-wasm` host: `index.html`, `main.js`, `aurora.css` and the seven local images |
| `Aurora.ViewModels.Tests` | MSTest coverage for search, filters, favourites, travellers, the trip planner and navigation |

The design work is deliberately visible in the file names: `AuroraStyles.xaml` holds the palette (forest, sage, cream, terracotta), Georgia for the display type and the card, button and eyebrow styles; `ExplorePage.xaml` is the only place that composes the hero, the discovery row and the two-column destination grid. Nothing in `Aurora.ViewModels` knows that a browser exists &mdash; navigation leaves through `IAuroraNavigator`, which the MAUI project implements on top of `NavigationPageHandler`.

```bash
# any static server works, the bundle talks to nobody
dotnet publish PlatformSamples/Aurora/Aurora.Ooui.Wasm/Aurora.Ooui.Wasm.csproj -c Release
cd PlatformSamples/Aurora/Aurora.Ooui.Wasm/bin/Release/net11.0/browser-wasm/publish
python -m http.server 8083      # http://localhost:8083/

# or run the view model tests
dotnet test PlatformSamples/Aurora/Aurora.ViewModels.Tests/Aurora.ViewModels.Tests.csproj
```

Four things are worth knowing if you build something similar:

- **Runtime XAML on purpose.** `Aurora.Maui` sets `MauiXamlInflator=Runtime` (and logs it as `MAUI1001`). Source-generated XAML failed on the cross-project `x:DataType` bindings and on the partial `InitializeComponent` signatures, and the runtime path is what the rest of these samples use.
- **A card template must be typified.** A `DataTemplate` that names a custom `ContentView` is inflated *after* the page, so a plain `<views:DestinationCard />` template produced an empty page. `AuroraPage` registers `new DataTemplate (static () => new DestinationCard ())` as a resource instead, and `DestinationCard` carries its own `AuroraStyles` dictionary because a `ContentView` is parsed before it is attached to a page.
- **Images need a base URI.** `ImageSource.FromUri` requires an absolute URI, so `RelativeImageSource` combines the model's relative path with `document.baseURI`, read once through the `auroraHost` JavaScript bridge. That is what makes the same bundle work at `/` and under the Pages subpath `/Ooui/aurora/`.
- **`aurora.css` fills the gaps the inline styles cannot.** The renderer writes grid columns inline, so the `max-width: 700px` block re-declares the hero, detail and card grids as `minmax(0, 1fr)`, hides the header's "Explore ↗" button and stacks the planner below the story. The `minmax(0, …)` matters: a plain `1fr` track refuses to shrink below its content and would push the page wider than a phone.

The photographs in `Aurora.Ooui.Wasm/wwwroot/images` are locally optimised WebP demo assets for the layout. They are not credited to a stock library, so replace them with your own licensed photography before reusing the design.

## Relay &mdash; the business app

`PlatformSamples/Relay` is Aurora's counterpart. Where Aurora asks how good a page can look, Relay asks whether the everyday parts of a line-of-business app work: a `Shell` with a flyout, tabs, routes and deep links, a grouped list with swipe actions with multi-selection and bulk actions, dialogs, forms with validation, pickers for dates and times, and a theme switch. It is a small service desk &mdash; a ticket inbox, ticket details with a conversation and a reply box, a new-ticket form, customer editing, reports with charts and agent settings.

| Project | Contents |
| --- | --- |
| `Relay.Core` | `Ticket`, `Customer`, `Agent`, `RelaySettings` and the in-memory services, plus the `IDialogService`, `IRelayNavigator`, `IThemeService`, `IDeviceServices`, `INetworkStatus`, `IAppEnvironment` and `IKeyValueStore` seams |
| `Relay.ViewModels` | `InboxViewModel`, `TicketDetailViewModel`, `NewTicketViewModel`, `CustomersViewModel`, `CustomerDetailViewModel`, `ReportsViewModel`, `SettingsViewModel` &mdash; Community Toolkit MVVM only, no MAUI reference |
| `Relay.Maui` | `App`, `RelayShell` (a `Shell`: the service desk as a `FlyoutItem` with three tabs, Reports and Settings as flyout entries, `ticket` and `customer` as registered routes), seven XAML pages, `BarChartDrawable` for the charts, `RelayStyles` with light and dark colors, and the MAUI implementations of the seams (plain MAUI Essentials, no Ooui reference) |
| `Relay.Ooui.Wasm` | the `browser-wasm` host with `UseOouiEssentials()`, Inter and an 8 KB subset of the Lucide icon font |
| `Relay.ViewModels.Tests` | MSTest coverage for filtering, grouping, bulk assignment, validation, replies, unsaved changes and settings |

The pages use only MAUI: `AppThemeBinding` for every color, `AdaptiveTrigger` states for narrow windows, `DataTrigger`s for priority and overdue markers, `RadioButtonGroup.SelectedValue` for the scope and priority choices, `SelectionChangedCommand` for multi-selection, `TapGestureRecognizer` for rows and cards, `DisplayAlertAsync`/`DisplayActionSheetAsync` behind `IDialogService`, a `SwipeView` on every inbox row (Take, Resolve), and on Reports two `GraphicsView` bar charts (a tap on a bar shows its number) and a `CarouselView` of customers with an `IndicatorView`. Navigation goes through `Shell.GoToAsync` (`ticket?number=1042`, `customer?id=…`, `..`), and the pages receive their parameters with `IQueryAttributable`. The texts are English in every browser: dates and counts are formatted with a fixed culture rather than the browser's.

Relay also exercises the Essentials: a new ticket takes attachments through `FilePicker`, a ticket can be copied (`Clipboard`) and shared (`Share`), a customer can be mailed and called (`Email`, `PhoneDialer`), the inbox shows a banner while the browser is offline (`Connectivity`), Settings show a "This device" card (`AppInfo`, `DeviceInfo`, `DeviceDisplay`) and are kept in `Preferences`, so a saved theme survives a reload, and the System theme follows the browser.

Building it found what the framework still lacked: gesture recognizers did nothing, dialogs never completed because the window had no handler, tabs ignored their icons, native controls ignored a dark app theme, pickers kept the browser frame, and `Shell`, `FlyoutPage`, `CarouselView`, `IndicatorView`, `SwipeView` and `GraphicsView` had no handler at all. Each has a test in `Ooui.Maui.Tests`, and `.github/scripts/relay_browser_check.py` drives the published app in Chromium on every CI run.

```bash
dotnet publish PlatformSamples/Relay/Relay.Ooui.Wasm/Relay.Ooui.Wasm.csproj -c Release -o site/relay
python -m http.server 8105 --directory site/relay
# the same checks CI runs (pip install playwright && python -m playwright install chromium)
python .github/scripts/relay_browser_check.py http://localhost:8105/ screenshots
```

## One MAUI app, three backends

`PlatformSamples/SampleApp` is the answer to a stricter question than the samples above: take an ordinary MAUI app — the app template's counter page plus a second page — split it the way a real MAUI solution is split, and then host *that* app on three different web backends without touching it.

The app is four projects that know nothing about Ooui or HTML:

| Project | Contains |
| --- | --- |
| `Sample.Models` | `BackendInfo`, `BackendKind`, `AppRoute` — data only, no packages |
| `Sample.Services` | `ICounterService`, `IAppNavigator`, `IStateStore` and their default implementations |
| `Sample.ViewModels` | `MainViewModel`, `DetailsViewModel` — Community Toolkit MVVM, `[ObservableProperty]`, `[RelayCommand]` |
| `Sample.Maui` | `App`, the two XAML pages, the styles and the DI wiring (`AddSampleApp`) |

Three hosts then reference those projects and differ only in how a page reaches a browser:

| Host | `net11.0` | Front end |
| --- | --- | --- |
| `Sample.Ooui.Wasm` | `browser-wasm`, published bundle | the whole app runs in the tab; Ooui writes into the DOM |
| `Sample.Ooui.AspNetCore` | Kestrel | one `ElementResult` per request, kept live over `/ooui.ws` |
| `Sample.Ooui.AspNetCoreWasm` | Kestrel + `browser-wasm` | the same app twice: Kestrel at `/`, the bundle at `/wasm/` |

```bash
dotnet run --project PlatformSamples/SampleApp/Sample.Ooui.AspNetCore/Sample.Ooui.AspNetCore.csproj   # http://localhost:8101

# the WebAssembly half needs its own publish with a runtime identifier
dotnet publish PlatformSamples/SampleApp/Sample.Ooui.Wasm/Sample.Ooui.Wasm.csproj -c Release
dotnet run --project PlatformSamples/SampleApp/Sample.Ooui.AspNetCoreWasm/Sample.Ooui.AspNetCoreWasm.csproj   # / and /wasm/ on 8103
```

The published bundle of `Sample.Ooui.Wasm` is also a complete website on its own — any static file server can host it, no Ooui server needed:

```bash
cd PlatformSamples/SampleApp/Sample.Ooui.Wasm/bin/Release/net11.0/browser-wasm/publish
python -m http.server 8102      # http://localhost:8102/
```

What makes one view model work on all of them is that navigation is a service, not a platform call. `IAppNavigator` (`NavigateAsync (AppRoute)`, `GoBackAsync ()`) is the only seam: the view models never see a `NavigationPage`, and each host decides what a navigation means. In all three hosts it means the real thing, because `NavigationPageHandler` keeps the page stack of a session alive — on WebAssembly in the tab itself, on ASP.NET Core in the browser's WebSocket session. Pushing `DetailsPage` is therefore a push in every host, and the back button and `window.location.hash` (`#/main`, `#/main/details`) behave the same.

Two details are worth knowing if you build your own host:

- **Session-scoped state.** `IStateStore` has an in-memory default for process-wide state. The ASP.NET Core hosts replace it per request with `UserSessionStateStore`, which stores into `HttpContext.GetOouiUserSession ()`, so the counter of one browser survives a reload without leaking into another browser.
- **Per-request view models.** `SamplePages.CreateSessionRoot (services, counter)` builds the `NavigationPage` *and* the navigator that pushes onto it (`ActivatorUtilities.CreateInstance` passes the request's counter service into both the page's view model and the pushed one). The live hosts use `CreateRootPage (services)` and let DI do the same job.

Verified in Chromium with Playwright on every path: the counter increments, `DetailsPage` is pushed and popped, the hash follows the stack, no JavaScript errors — and on ASP.NET Core the counter survives a full page reload.

### The samples on GitHub Pages

`.github/workflows/pages.yml` publishes every WebAssembly sample to GitHub Pages on each push:

| Path | Sample |
| --- | --- |
| `/aurora/` | `Aurora.Ooui.Wasm` — the Aurora design showcase |
| `/relay/` | `Relay.Ooui.Wasm` — the Relay service desk |
| `/ooui-maui/` | `Sample.Ooui.Wasm` — the four-project MAUI app |
| `/browser-wasm-maui/` | `BrowserWasmMaui` — the MAUI demo page |
| `/browser-wasm/` | `BrowserWasm` — Ooui without MAUI |

The site root is `.github/pages/index.html`, and each bundle is copied into its own folder, so the samples are served from a subpath exactly as a project page does (`https://agredo.github.io/Ooui/`). That works because the bundles reference their scripts relatively (`ooui-client.js`, `main.js`) and talk to no server. `.nojekyll` keeps Jekyll away from the hundreds of bundle files.

Only the browser builds can be hosted this way — `Sample.Ooui.AspNetCore`, `Sample.Ooui.AspNetCoreWasm`, `AspNetCoreMaui`, `AspNetCoreMauiWasm`, `AspNetCoreMvc` and `ConsoleNet11` need a process, so the landing page lists them with the `dotnet run` command that starts them. Publishing needs no workload on the runner: the MAUI SDK arrives through the `Microsoft.Maui.Controls` package reference.

To turn it on, enable Pages once in the repository settings (Settings → Pages → Source: **GitHub Actions**); the workflow cannot do that itself. A branch other than `master` also needs an entry in the `github-pages` environment's deployment branch policy, otherwise the deploy step is rejected after a successful build. To reproduce the site locally:

```bash
dotnet publish PlatformSamples/SampleApp/Sample.Ooui.Wasm/Sample.Ooui.Wasm.csproj -c Release -o site/ooui-maui
dotnet publish PlatformSamples/BrowserWasmMaui/BrowserWasmMaui.csproj -c Release -o site/browser-wasm-maui
dotnet publish PlatformSamples/BrowserWasm/BrowserWasm.csproj -c Release -o site/browser-wasm
dotnet publish PlatformSamples/Aurora/Aurora.Ooui.Wasm/Aurora.Ooui.Wasm.csproj -c Release -o site/aurora
dotnet publish PlatformSamples/Relay/Relay.Ooui.Wasm/Relay.Ooui.Wasm.csproj -c Release -o site/relay
cp .github/pages/index.html site/index.html && touch site/.nojekyll
python -m http.server 8104 --directory site
```

## Example App

Here is the complete source code to a fully collaborative button clicking app.

```csharp
using System;
using Ooui;

class Program
{
    static void Main(string[] args)
    {
        // Create the UI
        var button = new Button("Click me!");

        // Add some logic to it
        var count = 0;
        button.Click += (s, e) => {
            count++;
            button.Text = $"Clicked {count} times";
        };

        // Publishing makes an object available at a given URL
        // The user should be directed to http://localhost:8080/shared-button
        UI.Publish ("/shared-button", button);

        // Don't exit the app until someone hits return
        Console.ReadLine ();
    }
}
```

Make sure to add a reference to Ooui before you start running!

```bash
dotnet add package Ooui
dotnet run
```

With just that code, a web server that serves the HTML and web socket logic necessary for an interactive button will start.



## The Many Ways to Ooui

Ooui has been broken up into several packages to increase the variety of ways that it can be used. Here are some combinations to help you decide which way is best for you.

<table>
<thead><tr><th>Ooui</th><th>Ooui.AspNetCore</th><th>Ooui.Forms</th><th>WebAssembly</th><th></th></tr></thead>

<tr>
<td>&check;</td><td></td><td></td><td></td><td><a href="https://github.com/praeclarum/Ooui/wiki/Web-DOM-with-the-Built-in-Web-Server">Web DOM with the Built-in Web Server</a></td>
</tr>

<tr>
<td>&check;</td><td>&check;</td><td></td><td></td><td>Web DOM with ASP.NET Core</td>
</tr>

<tr>
<td>&check;</td><td>&check;</td><td>&check;</td><td></td><td>Xamarin.Forms with ASP.NET Core</td>
</tr>

<tr>
<td>&check;</td><td></td><td>&check;</td><td></td><td>Xamarin.Forms with the built-in web server</td>
</tr>

<tr>
<td>&check;</td><td></td><td></td><td>&check;</td><td><a href="PlatformSamples/BrowserWasm/BrowserWasm.csproj">Web DOM in the browser (BrowserWasm)</a></td>
</tr>

<tr>
<td>&check;</td><td></td><td>&check; (`Ooui.Maui`)</td><td>&check;</td><td><a href="PlatformSamples/BrowserWasmMaui/BrowserWasmMaui.csproj">MAUI 11 in the browser (BrowserWasmMaui)</a></td>
</tr>

</table>

In addition to the combinations above, the experimental `Ooui.Maui` project can be combined with `Ooui.AspNetCore`: register the Ooui handlers with `UseMauiApp<App>().UseOoui()`, expose the MAUI services as an `IMauiContext`, and return `new ElementResult (page.ToOouiElement (mauiContext))` from a controller. `PlatformSamples/AspNetCoreMaui` is a runnable example of exactly that combination.

That is one of the two rows that carry `Ooui.Maui` — and they can be mixed. `PlatformSamples/AspNetCoreMauiWasm` serves the page from `PlatformSamples/MauiDemoUi` twice: Kestrel renders it at `/` (as above) and the same page compiled to `browser-wasm` is served as a static bundle at `/wasm/` (as in `BrowserWasmMaui`), so one host demonstrates both.


## How it works

When the user requests a page, the page will connect to the server using a web socket. This socket is used to keep the server's in-memory model of the UI (the one you work with as a programmer) in sync with the actual UI shown to the user in their browser. This is done using a simple messaging protocol with JSON packets.

When the user clicks or otherwise interacts with the UI, those events are sent back over the web socket so that your code can deal with them.

In the case of web assembly, this same dataflow takes place. However, sockets are not used as all communication is done locally in the browser process.


## Contributing

Ooui is open source and I love merging PRs. Please fork away, and please obey the .editorconfig file. :-) Try to file issues for things that you want to work on *before* you start the work so that there's no duplicated effort. If you just want to help out, check out the issues and dive in!
