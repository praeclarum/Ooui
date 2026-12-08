# Ooui in ASP.NET Core

`Ooui.AspNetCore` puts Ooui elements, and MAUI pages rendered by `Ooui.Maui`, into your own ASP.NET Core app. [Back to the README](../README.md)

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

## MAUI pages in ASP.NET Core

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

Registering the context **as `IMauiContext`** is what lets the ASP.NET Core container resolve it in the controller. This per-request style of serving a page builds a fresh page for every request and does not keep a navigation stack, so the sample sticks to plain `ContentPage` roots; `Shell`, `NavigationPage` and the other interactive navigation handlers belong to the live hosts (the built-in server and WebAssembly), see [the MAUI reference](Maui.md).

## Multiple pages and session state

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

## One host, both rendering paths

`PlatformSamples/AspNetCoreMauiWasm` answers what the two previous samples only hint at: the *same* MAUI page is served by Kestrel and shipped to the browser as WebAssembly, so a visitor can switch between the two renderings of one class.

| Route | Rendered by |
| --- | --- |
| `/` | Kestrel: `page.ToOouiElement (mauiContext)` inside an `ElementResult`, updated over `/ooui.ws` |
| `/wasm/` | WebAssembly: `BrowserWasmMaui`'s published bundle, driving the DOM in the tab |

The page itself lives in `PlatformSamples/MauiDemoUi` — a plain `net11.0`/`UseMaui` library with no Ooui and no host reference. Both hosts project-reference it and only pass a `renderMode` string, which the page shows in its badge. Everything else is identical, which is the point: no HTML, no JavaScript, no per-host view code.

The page is written in **XAML** (`MauiDemoUi/DemoPage.xaml` plus a code-behind for the handlers), so the input format is XAML, the view objects are MAUI controls, and the output is HTML — once produced by Kestrel, once by WebAssembly. Any XAML page whose controls have an `Ooui.Maui` handler works the same way; the controls used here are `Label`, `Button`, `Entry`, `Switch`, `Slider`, `CheckBox`, `Border`, `ScrollView`, `CollectionView` and the stack layouts.

## MVVM with the Community Toolkit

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

## Combining the packages

In addition to the combinations above, the experimental `Ooui.Maui` project can be combined with `Ooui.AspNetCore`: register the Ooui handlers with `UseMauiApp<App>().UseOoui()`, expose the MAUI services as an `IMauiContext`, and return `new ElementResult (page.ToOouiElement (mauiContext))` from a controller. `PlatformSamples/AspNetCoreMaui` is a runnable example of exactly that combination.

That is one of the two rows that carry `Ooui.Maui` — and they can be mixed. `PlatformSamples/AspNetCoreMauiWasm` serves the page from `PlatformSamples/MauiDemoUi` twice: Kestrel renders it at `/` (as above) and the same page compiled to `browser-wasm` is served as a static bundle at `/wasm/` (as in `BrowserWasmMaui`), so one host demonstrates both.
