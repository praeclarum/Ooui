# The samples

Everything under `PlatformSamples/` targets `net11.0`. The browser builds are live on [praeclarum.github.io/Ooui](https://praeclarum.github.io/Ooui/) (the Pages workflow deploys `master`); the server hosts start with `dotnet run`. [Back to the README](../README.md)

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

- **Plain MAUI projects.** `Aurora.Maui` and `Relay.Maui` are ordinary net11.0 libraries that reference `Microsoft.Maui.Controls`. Their XAML is compiled by MAUI's default source generator, so `x:Name` fields, compiled `x:DataType` bindings and `InitializeComponent` work as in any MAUI app, and the HybridWebView's `SetInvokeJavaScriptTarget` is generated for trimming.
- **A card template must be typified.** A `DataTemplate` that names a custom `ContentView` is inflated *after* the page, so a plain `<views:DestinationCard />` template produced an empty page. `AuroraPage` registers `new DataTemplate (static () => new DestinationCard ())` as a resource instead, and `DestinationCard` carries its own `AuroraStyles` dictionary because a `ContentView` is parsed before it is attached to a page.
- **Images are plain file names.** The view models expose paths such as `images/lofoten.webp` and the XAML binds them straight to `Image.Source`. Ooui.Maui hands a file name to the browser as a relative URL, so the same bundle finds its images at `/` and under the Pages subpath `/Ooui/aurora/`.
- **`aurora.css` fills the gaps the inline styles cannot.** The renderer writes grid columns inline, so the `max-width: 700px` block re-declares the hero, detail and card grids as `minmax(0, 1fr)`, hides the header's "Explore ↗" button and stacks the planner below the story. The `minmax(0, …)` matters: a plain `1fr` track refuses to shrink below its content and would push the page wider than a phone.

The photographs in `Aurora.Ooui.Wasm/wwwroot/images` are locally optimised WebP demo assets for the layout. They are not credited to a stock library, so replace them with your own licensed photography before reusing the design.

## Relay &mdash; the business app

`PlatformSamples/Relay` is Aurora's counterpart. Where Aurora asks how good a page can look, Relay asks whether the everyday parts of a line-of-business app work: a `Shell` with a flyout, tabs, routes and deep links, a grouped list with swipe actions with multi-selection and bulk actions, dialogs, forms with validation, pickers for dates and times, and a theme switch. It is a small service desk &mdash; a ticket inbox, ticket details with a conversation and a reply box, a new-ticket form, customer editing, reports with charts and agent settings.

| Project | Contents |
| --- | --- |
| `Relay.Core` | `Ticket`, `Customer`, `Agent`, `RelaySettings` and the in-memory services, plus the `IDialogService`, `IRelayNavigator`, `IThemeService`, `IDeviceServices`, `INetworkStatus`, `IAppEnvironment` and `IKeyValueStore` seams |
| `Relay.ViewModels` | `InboxViewModel`, `TicketDetailViewModel`, `NewTicketViewModel`, `CustomersViewModel`, `CustomerDetailViewModel`, `ReportsViewModel`, `SettingsViewModel` &mdash; Community Toolkit MVVM only, no MAUI reference |
| `Relay.Maui` | `App`, `RelayShell` (a XAML `Shell` whose pages come from the service container through `ContentTemplate`: the service desk as a `FlyoutItem` with three tabs, Reports and Settings as flyout entries, `ticket` and `customer` as registered routes), eight XAML pages (About Relay is a modal page), `BarChartDrawable` for the charts, `RelayStyles` with light and dark colors, and the MAUI implementations of the seams (plain MAUI Essentials, no Ooui reference) |
| `Relay.Ooui.Wasm` | the `browser-wasm` host with `UseOouiEssentials()`, Inter and an 8 KB subset of the Lucide icon font |
| `Relay.ViewModels.Tests` | MSTest coverage for filtering, grouping, bulk assignment, validation, replies, unsaved changes and settings |

The pages use only MAUI: `AppThemeBinding` for every color, `AdaptiveTrigger` states for narrow windows, `DataTrigger`s for priority and overdue markers, `RadioButtonGroup.SelectedValue` for the scope and priority choices, `SelectionChangedCommand` for multi-selection, `TapGestureRecognizer` for rows and cards, `DisplayAlertAsync`/`DisplayActionSheetAsync` behind `IDialogService`, a `SwipeView` and a context menu (`FlyoutBase.ContextFlyout`) on every inbox row (Open, Take, Resolve), a menu bar on the inbox (`MenuBarItems` with Alt+N, Alt+R and F1), on Reports two `GraphicsView` bar charts (a tap on a bar shows its number), a drag-and-drop workload board (unassigned tickets onto an agent) and a `CarouselView` of customers with an `IndicatorView`, and *About Relay* as a modal page: a logo drawn with shapes, `FormattedText` with a link, a `TableView`, release notes in a `WebView` and a `HybridWebView` page (`wwwroot/hybrid/index.html`) that calls the app with `InvokeDotNet` and pings it with raw messages. Navigation goes through `Shell.GoToAsync` (`ticket?number=1042`, `customer?id=…`, `..`), and the pages receive their parameters with `IQueryAttributable`. The texts are English in every browser: dates and counts are formatted with a fixed culture rather than the browser's.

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

## The samples on GitHub Pages

`.github/workflows/pages.yml` publishes every WebAssembly sample to GitHub Pages on each push:

| Path | Sample |
| --- | --- |
| `/aurora/` | `Aurora.Ooui.Wasm` — the Aurora design showcase |
| `/relay/` | `Relay.Ooui.Wasm` — the Relay service desk |
| `/ooui-maui/` | `Sample.Ooui.Wasm` — the four-project MAUI app |
| `/browser-wasm-maui/` | `BrowserWasmMaui` — the MAUI demo page |
| `/browser-wasm/` | `BrowserWasm` — Ooui without MAUI |

The site root is `.github/pages/index.html`, and each bundle is copied into its own folder, so the samples are served from a subpath exactly as a project page does (`https://praeclarum.github.io/Ooui/`). That works because the bundles reference their scripts relatively (`ooui-client.js`, `main.js`) and talk to no server. `.nojekyll` keeps Jekyll away from the hundreds of bundle files.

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
