# .NET MAUI on Ooui

`Ooui.Maui` renders a real .NET MAUI 11 app into the DOM through native MAUI handlers &mdash; on the built-in server, in ASP.NET Core or entirely inside the browser. This is the reference: what is mapped, how navigation and themes behave, what Essentials do in a browser, and what is still missing. [Back to the README](../README.md)

## Getting started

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

Run the included interactive showcase and open <http://localhost:8080/>. The main screen is a MAUI `ContentPage` in [`PlatformSamples/ConsoleNet11/MainPage.xaml`](../PlatformSamples/ConsoleNet11/MainPage.xaml) hosted in a `NavigationPage` — layouts, styles, bindings and the `<local:PercentageConverter>` resource are XAML, the code-behind only holds the click handlers. It demonstrates data binding, validation and focus, form editing and reset, save/busy feedback, activity filtering, scrolling, responsive cards, and independent browser sessions. The "Open details" button pushes [`Pages/DetailsPage.xaml`](../PlatformSamples/ConsoleNet11/Pages/DetailsPage.xaml), which keeps the browser history in sync with the server-side navigation stack.

```bash
dotnet run --project PlatformSamples/ConsoleNet11/ConsoleNet11.csproj
```

Each WebSocket connection creates its own window and view hierarchy. Closing the connection disconnects the handlers and destroys that window. Shared application services are still shared, so per-user state belongs in the window or page rather than in singleton services.

## What is mapped

| Area | Controls and behavior |
| ---- | --------------------- |
| Pages and layout | `ContentPage`, `ContentView`, vertical/horizontal stacks, `Grid` (`Grid.Row`/`Grid.Column` and spans; as in MAUI, a child without a position sits in the first cell), `FlexLayout`, `ScrollView`, `Border`, `BoxView` |
| Navigation | `NavigationPage` with a back button and title bar (`PushAsync`, `PopAsync`, `PopToRootAsync`, `BarBackgroundColor`, `BarTextColor`, `HasNavigationBar`), `TabbedPage` with a tab bar and switchable pages |
| Shell | `Shell` with `FlyoutItem`/`TabBar`/`Tab`/`ShellContent` (including `FlyoutDisplayOptions.AsMultipleItems`, `MenuItem`s, `FlyoutHeader`/`FlyoutFooter`), a flyout that is a sidebar from 1008 px and a drawer behind a menu button below (`FlyoutBehavior`, `FlyoutIsPresented`, `FlyoutWidth`, Escape and backdrop close it), a bottom tab bar per item (at the bottom of narrow windows) and top tabs per section, the navigation bar with back button, `Title`, `TitleView`, `ToolbarItems` and `NavBarIsVisible`, the Shell appearance colors (`BackgroundColor`, `ForegroundColor`, `TitleColor`, `TabBar…`, `FlyoutBackgroundColor`) as CSS variables, and routing: `Routing.RegisterRoute`, `GoToAsync` with relative and absolute routes, `..`, query parameters (`IQueryAttributable`, `QueryProperty`) and per-section stacks. The route is the URL hash (`#//desk/inbox/ticket?number=1042`), so the browser back button, bookmarks and reloads are deep links |
| FlyoutPage | `Flyout` and `Detail` side by side when MAUI's `ShouldShowSplitMode` says so (`FlyoutLayoutBehavior`, the window width), otherwise a drawer with a menu button — in the page's own bar or in the bar of a `NavigationPage` detail; `IsPresented` opens and closes it |
| Carousel, swipe and drawing | `CarouselView` as a scroll-snap strip (`ItemTemplate`, `Position`, `CurrentItem`, `PeekAreaInsets`, `ItemSpacing`, `IsSwipeEnabled`, `Loop` for the arrow keys, `ScrollTo`, mouse drag), `IndicatorView` (dots or `IndicatorTemplate`, `IndicatorSize`, colors, `MaximumVisible`, `HideSingle`; a dot is a tab that moves the carousel); `SwipeView` with left/right/top/bottom `SwipeItems` (`Reveal` and `Execute` modes, `SwipeBehaviorOnInvoked`, `Threshold`, `Open`/`Close`, swipe events, `SwipeItemView`) driven by touch, pen or mouse and by the arrow keys; `GraphicsView` with any `IDrawable`: the `ICanvas` calls (paths, arcs, rounded shapes, text, gradients, shadows, dashes, clips, transforms) are recorded on the server and replayed on a `<canvas>` at the screen's pixel ratio, redrawn on resize and `Invalidate()`, with `StartInteraction`/`DragInteraction`/`EndInteraction` and hover |
| Forms | `Entry`, `Editor`, `CheckBox`, `RadioButton`, `Switch`, `Slider`, `Stepper`, `Picker`, `DatePicker`, `TimePicker`, `SearchBar` |
| Display and feedback | `Label`, `Button`, `ImageButton`, `Image`, `ProgressBar`, `ActivityIndicator`, focus requests |
| Shapes and images on a canvas | `Rectangle`, `RoundRectangle`, `Ellipse`, `Line`, `Polyline`, `Polygon` and `Path` are drawn by MAUI's own `ShapeDrawable` into the same recorder as `GraphicsView` (`Fill` and `Stroke` with gradients, `StrokeThickness`, dashes, caps, joins, `Aspect`, `FillRule`, `Path.RenderTransform`); a shape stretches like any view, and a line, polyline, polygon or path without a requested size takes the size of its geometry. `ICanvas.DrawImage` draws MAUI's `PlatformImage` (or any image that saves itself as PNG) from its bytes |
| Web content | `WebView` is an iframe: `UrlWebViewSource` sets its address, `HtmlWebViewSource` its document with `BaseUrl` as `<base>`; `Navigating` (cancellable) runs before every load the app starts, before link clicks in same-origin pages and for back, forward and reload, `Navigated` after the load; `GoBack`/`GoForward`/`CanGoBack`/`CanGoForward` use a history the handler keeps; `Eval` and `EvaluateJavaScriptAsync` run in same-origin pages. `HybridWebView` loads `{HybridRoot}/{DefaultFile}` from the site the app is served from (publish the folder next to the WebAssembly app or serve it from ASP.NET Core) with MAUI's own `hybridwebview.js` and a small shim in place of the native web view: `SendRawMessage`/`RawMessageReceived`, `InvokeDotNet` (through the `InvokeJavaScriptTarget` or a custom `Invoker`), `InvokeJavaScriptAsync` and `EvaluateJavaScriptAsync` work as on the other platforms |
| Menus | `FlyoutBase.ContextFlyout` with a `MenuFlyout` (items, sub-items, separators, icons, accelerators shown) opens on right click, long press on touch screens and the context menu key; a cell's `ContextActions` do the same in `ListView` and `TableView`. A page's `MenuBarItems` become a menu bar above the window; its `KeyboardAccelerators` work while the page is shown. Menus are keyboard accessible: arrow keys, Home, End, Enter, Escape |
| Modal pages | `PushModalAsync`/`PopModalAsync` (and Shell's modal presentation) use MAUI's `IModalNavigationPlatformFactory`: the page fills a layer above the window, the pages underneath become inert, Escape acts as the back button, an animated push slides in |
| Collections | `CollectionView` with `ItemsSource` (including `INotifyCollectionChanged`), `ItemTemplate`, `EmptyView`/`EmptyViewTemplate`, header and footer, grouping (`IsGrouped` with group header and footer templates), single/multiple selection, vertical/horizontal/grid `ItemsLayout` with `ItemSpacing`, scroll events and `ScrollTo`; `RefreshView` with a browser refresh bar; deprecated `ListView` and `TableView` with `TextCell`, `ImageCell`, `SwitchCell`, `EntryCell` and `ViewCell` (cells follow their properties), `ItemTapped`, selection, separators and `ContextActions`; `TableView` shows its sections grouped as on a settings page (`Intent`, `RowHeight`, `HasUnevenRows`) |
| Brushes and shadows | `Background` accepts any MAUI brush: a solid paint becomes `background-color`, `LinearGradientBrush` and `RadialGradientBrush` become CSS gradients with their stops, offsets, direction and center (also on `BoxView.Fill`), and `Shadow` becomes `box-shadow` with the brush color, `Opacity`, `Radius` and `Offset` |
| Layout and alignment | `Margin` writes `margin-*`; `HorizontalOptions`/`VerticalOptions` write `justify-self`/`align-self` in a `Grid` and `align-self` in a stack, where the stack's own orientation decides which of the two applies; the single child of a `ContentView`, `Border` or `ContentPage` fills it unless its options say otherwise; star tracks become `minmax(0, Nfr)`, so an image cannot push a column wider than its share, and a `Grid` without `ColumnDefinitions` has one star column as in MAUI |
| Fonts, icons and semantics | `ConfigureFonts` works: every registered font becomes an `@font-face` rule whose family is its alias, loaded from `OouiOptions.FontsPath` (`fonts/` relative to the page); variable fonts can declare their weight range in `OouiOptions.VariableFontWeights`. `Button.ImageSource` shows a `FontImageSource` glyph (or an image) beside the text as `ContentLayout` places it, so icon fonts work in buttons and labels. `SemanticProperties.HeadingLevel` becomes `role="heading"` with `aria-level`, `Description` becomes `aria-label` (`alt` on images, which are decorative with an empty `alt` otherwise) and `Hint` becomes `aria-description`. An `Entry`, `Editor` or `SearchBar` with a `Background` drops the browser's input frame; `Stepper` is a pair of − and + buttons |
| Gestures and dialogs | `TapGestureRecognizer` (click, double click, secondary button) and `PointerGestureRecognizer` (enter, exit, press, release, and moves when a `PointerMovedCommand` is set) work through MAUI's public `SendTapped`/`SendPointer…`; `PanGestureRecognizer` (total distance from a few pixels of movement, `TouchPoints`), `PinchGestureRecognizer` (two pointers, or a trackpad pinch, which browsers send as a wheel with Ctrl; the scale step and its origin relative to the view), `SwipeGestureRecognizer` (decided by MAUI's `Threshold` when the pointer lifts) and `LongPressGestureRecognizer` (`MinimumPressDuration`, `AllowableMovement`, the `LongPressing` states) follow touch, pen and mouse, keep the pointer while they run and leave the browser the scroll directions they do not use; `DragGestureRecognizer` and `DropGestureRecognizer` use the browser's drag and drop, with MAUI's `DataPackage` travelling inside the app and text arriving from elsewhere; a tappable element that is not a control becomes keyboard reachable (`role="button"`, `tabindex="0"`, Enter and Space). Every session gives its window a `WindowHandler`, and `DisplayAlertAsync`, `DisplayActionSheetAsync` and `DisplayPromptAsync` render as modal HTML dialogs (`OouiDialogs`, the public `IAlertManagerSubscription`) that follow the app theme and cancel on Escape. `TabbedPage` tabs show their `IconImageSource` |
| Themes | `AppThemeBinding` and `Application.UserAppTheme` switch colors as on the other platforms, and the session's `color-scheme` follows `RequestedTheme`, so native radios, selects and date inputs match a dark theme. Without Essentials the browser's own preference (`prefers-color-scheme`) is not reported to MAUI and `PlatformAppTheme` stays `Unspecified`, which MAUI treats as light; with `UseOouiEssentials()` it follows the browser |
| Window and visual states | The browser viewport is the MAUI window: its size arrives at session start and after every resize through `IWindow.FrameChanged`, so `Window.Width`, `Window.SizeChanged` and `AdaptiveTrigger` work and responsive layouts are written as visual states in XAML. `PointerOver`, `Pressed` (buttons), `Focused` and `Unfocused` states follow the mouse and the browser focus; listeners are only attached to views whose visual state groups use them |

`Grid` places children exactly like MAUI: a child without `Grid.Row`/`Grid.Column` sits in cell (0, 0), so overlays (an image, a scrim and a caption) need no extra attributes, and children meant for other cells say so.

## Properties, forms and visual states

Common text, font, color, sizing, padding, margin, alignment, transformation, interaction, and enabled/visibility properties are mapped by the browser handlers. Browser edits update MAUI properties and bindings, while server-side changes update live DOM form values.

Form controls also carry the browser affordances that MAUI exposes: `Keyboard` selects the input type and `inputmode` (numeric keyboards get `inputmode="decimal"` and stay `type="text"`, so no spinner or rejected text), `IsSpellCheckEnabled` writes `spellcheck`, `MaxLength` writes `maxlength` (cleared for MAUI's unlimited default), and `ReturnType` writes `enterkeyhint` and raises `Completed` on Enter. A `DatePicker` or `TimePicker` with a custom `Format` keeps the native input — it stays responsible for the picker, the value and the browser form submission — but hides it under the formatted text, so `Format="dd.MM.yyyy"` or `Format="HH:mm"` shows through. Visual states work as well: a `VisualStateManager` group named `Valid`/`Invalid` (as used by the `CommunityToolkit.Maui` validation behaviors in the sample) repaints the mapped colors.

## Navigation and the address bar

`Shell` owns the address bar: its current location is the URL hash (`#//desk/inbox/ticket?number=1042`), written as the app navigates and read back when the browser navigates. Opening such a URL, reloading or pressing the browser's back button is a `GoToAsync` to that route, so every page reached through a route is a deep link; addresses the browser asked for replace their history entry instead of adding one, and pops replace too.

A `NavigationPage` keeps the browser history in sync with its server-side navigation stack. Pushing a page writes a hash built from the page names (`#/main/details`) through `window.location.hash`, so the browser back button pops the page; in-app back buttons and `PopAsync` rewrite the hash without adding a history entry. The stack itself always lives on the server — the hash is a mirror, not the source of truth, and deep links to a page that is not on the current stack are ignored.

## Essentials in the browser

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

Three MAUI limits show through: `FileResult.OpenReadAsync()` exists only in MAUI's platform builds, so picked files are read with `OpenReadStreamAsync()` from the package (it calls `OpenReadAsync` on the other platforms); MAUI's predefined file types (`PickOptions.Images`) throw outside those builds, so use your own `FilePickerFileType` or `new BrowserPickOptions(".pdf", "image/*")`; and file dialogs, clipboard writes and sharing need a click, so call them straight from the command. Details are in [`Ooui.Maui.Essentials/README.md`](../Ooui.Maui.Essentials/README.md).

## Limitations

This remains an experimental browser backend, **not a complete MAUI web platform**. Localization infrastructure is not implemented, and accessibility covers `SemanticProperties` only. Only `Shell` turns the URL into a deep link; a `NavigationPage` or `TabbedPage` mirrors its stack in the hash, but bookmarks and reloads start at its root page. `BlazorWebView` is not supported: it hosts Blazor inside a native web view, and in a browser a Blazor app runs on its own. `GraphicsView` measures text with an estimate (`GetStringSize`), a `WebView` cannot change the browser's user agent or cookies, cannot frame sites that forbid it (`X-Frame-Options`) and can only script pages of its own origin, keyboard accelerators the browser reserves (Ctrl+N, Ctrl+T, Ctrl+W) stay with the browser, and a drag that started cannot be cancelled by `DragStartingEventArgs.Cancel` (the drop is then ignored). Layout uses browser CSS rather than complete MAUI text measurement and native layout semantics. `CollectionView` and `CarouselView` render every item at once (no virtualization), and drag-and-drop reordering is not supported. `RefreshView` draws its own refresh button instead of a pull gesture, and a change inside a group re-renders the whole grouped list. `Image` currently supports URL and file-name sources (a file name is resolved relative to the page, like fonts), a custom `DatePicker`/`TimePicker` `Format` changes only the resting text (the open browser picker still follows the browser locale), a gradient `Stroke` is reduced to its start color because a CSS border carries one color, and `Image` cannot show a `FontImageSource` (buttons can). The built-in server hosts application logic and per-session state on the server; it is not a client-side MAUI runtime. Production deployment, authentication, reconnect behavior, and scale-out require additional application design and validation.

Run the focused handler and session tests with:

```bash
dotnet test Ooui.Maui.Tests/Ooui.Maui.Tests.csproj
```
