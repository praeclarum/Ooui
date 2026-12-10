# Ooui Web Framework <img src="https://raw.githubusercontent.com/praeclarum/Ooui/master/Documentation/Icon.png" height="32"> 

[![Build Status](https://github.com/praeclarum/Ooui/actions/workflows/build.yml/badge.svg)](https://github.com/praeclarum/Ooui/actions/workflows/build.yml)

| Version | Package | Description |
| ------- | ------- | ----------- |
| [![NuGet Package](https://img.shields.io/nuget/v/Ooui.svg)](https://www.nuget.org/packages/Ooui) | [Ooui](https://www.nuget.org/packages/Ooui) | Core library with HTML elements and a server |
| [![NuGet Package](https://img.shields.io/nuget/v/Ooui.AspNetCore.svg)](https://www.nuget.org/packages/Ooui.AspNetCore) | [Ooui.AspNetCore](https://www.nuget.org/packages/Ooui.AspNetCore) | Integration with ASP.NET Core (now `net11.0`) |
| [![NuGet Package](https://img.shields.io/nuget/v/Ooui.Forms.svg)](https://www.nuget.org/packages/Ooui.Forms) | [Ooui.Forms](https://www.nuget.org/packages/Ooui.Forms) | Xamarin.Forms backend using Ooui ([Status](Documentation/OouiFormsStatus.md)) |
| *new, experimental* | [Ooui.Maui](Ooui.Maui/Ooui.Maui.csproj) | .NET MAUI 11 backend using Ooui &mdash; native MAUI handlers that render into the DOM ([Reference](Documentation/Maui.md)) |
| *new, experimental* | [Ooui.Maui.Essentials](Ooui.Maui.Essentials/README.md) | MAUI Essentials (`FilePicker`, `Preferences`, `Clipboard`, `Share`, …) implemented with browser APIs |
| *retired* | ~~Ooui.Wasm~~ | Replaced by plain `browser-wasm` builds of .NET 11 &mdash; no extra package needed ([How](Documentation/WebAssembly.md)) |

The two new packages are in **alpha**: the Build workflow packs them as `0.15.x-alpha` on every push (the `nuget-packages` artifact), next to the 0.15.x builds of the existing packages; none of them is on nuget.org yet.

Ooui (pronounced *weee!*) is a small cross-platform UI library for .NET that uses web technologies.

It presents a classic object-oriented UI API that controls a dumb browser. With Ooui, you get the full power of your favorite .NET programming language *plus* the ability to interact with your app using any device.

And now that dumb browser can also play host to a whole .NET MAUI app. Write your pages in XAML, bind them to your view models, navigate with `Shell` &mdash; and Ooui turns it all into HTML, either from a server or from right inside the browser tab.


## Try it Online

The WebAssembly samples are published to GitHub Pages on every push. Nothing in them talks to a server &mdash; that's .NET running in your browser:

| Sample | What it shows |
| ------ | ------------- |
| [Relay](https://praeclarum.github.io/Ooui/relay/) | A service desk built like a real line-of-business app: `Shell` with a flyout, tabs and deep links, swipe actions, charts, dialogs, validated forms and a dark theme |
| [Aurora](https://praeclarum.github.io/Ooui/aurora/) | A travel journal that asks how good a MAUI page can look when Ooui renders it |
| [Ooui + MAUI](https://praeclarum.github.io/Ooui/ooui-maui/) | The MAUI app template's counter, split into models, services, view models and pages |
| [MAUI demo page](https://praeclarum.github.io/Ooui/browser-wasm-maui/) | One XAML page with the common controls and an MVVM task list |
| [Plain Ooui](https://praeclarum.github.io/Ooui/browser-wasm/) | Ooui elements without MAUI, compiled to WebAssembly |

For the original samples from the Ooui server and Xamarin.Forms days, head on over to [http://ooui.mecha.parts](http://ooui.mecha.parts).


## Try the Samples Locally

```bash
git clone git@github.com:praeclarum/Ooui.git
cd Ooui

dotnet run --project Samples/Samples.csproj
```

This will open the default starting page for the Samples. Now point your browser at [http://localhost:8080/shared-button](http://localhost:8080/shared-button)

You should see a button that tracks the number of times it was clicked. The source code for that button is shown in the example below.

Everything in the solution targets .NET 11, so you need the .NET 11 SDK. No MAUI workload is required &mdash; the MAUI SDK comes in through the `Microsoft.Maui.Controls` package. To build and run every test:

```bash
dotnet build Ooui.sln
dotnet test Ooui.sln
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


## Ooui + .NET MAUI

`Ooui.Maui` is a MAUI backend whose platform views are Ooui elements. It uses MAUI 11's own handler architecture (not the retired Compatibility renderers), so your `MauiApp`, your XAML, your bindings and your view models stay exactly what they are on Android, iOS or Windows. Add `UseOoui()` and publish:

```csharp
using Microsoft.Maui.Hosting;
using Ooui.Maui;

var app = MauiApp.CreateBuilder ()
    .UseMauiApp<App> ()
    .UseOoui ()              // the Ooui handlers and a dispatcher
    .Build ();

app.Publish ();              // every browser that connects gets its own window
Thread.Sleep (Timeout.Infinite);
```

Run the interactive showcase with `dotnet run --project PlatformSamples/ConsoleNet11/ConsoleNet11.csproj` and open <http://localhost:8080/>. Each web socket connection gets its own MAUI window and view hierarchy; closing the connection tears it down again.

What works today, in short:

- **Pages and navigation.** `ContentPage`, `NavigationPage`, `TabbedPage`, `FlyoutPage` and `Shell` &mdash; with a flyout that is a sidebar on wide screens and a drawer on phones, tabs, `Routing.RegisterRoute`, `GoToAsync` with query parameters and `IQueryAttributable`. A Shell route is the URL (`#//desk/inbox/ticket?number=1042`), so the back button, bookmarks and reloads just work. `PushModalAsync` shows a page in a layer above the window.
- **Layouts.** Stacks, `Grid`, `FlexLayout`, `ScrollView`, `Border`, `ContentView`, margins, alignment, brushes and shadows, all mapped to CSS.
- **Controls.** All the form controls from `Entry` to `TimePicker`, `Label` (also with `FormattedText`), `Button`, `Image`, `CollectionView` (grouping, selection, grid layouts), `RefreshView`, `ListView` and `TableView` with all the cells, `CarouselView` with `IndicatorView`, `SwipeView`, `WebView` and `HybridWebView` in an iframe, and drawing: `GraphicsView` and the shapes, whose `ICanvas` drawing is replayed on a `<canvas>`.
- **The app around them.** `DisplayAlertAsync` and friends as HTML dialogs, context menus and the desktop menu bar with working shortcuts, every gesture recognizer (tap, pointer, pan, pinch, swipe, long press, drag and drop), visual states and `AdaptiveTrigger` driven by the browser window, `AppThemeBinding` with a real dark mode, registered fonts and icon fonts, and `SemanticProperties` as ARIA.
- **Essentials.** In WebAssembly apps, `builder.UseOouiEssentials ()` from `Ooui.Maui.Essentials` adds file and media pickers, `Preferences` in `localStorage`, clipboard, share, links, mail and phone, connectivity, device and display information.

### The controls

| Area | Supported |
| ---- | --------- |
| Pages | `ContentPage`, `NavigationPage`, `TabbedPage`, `FlyoutPage`, `Shell` (`FlyoutItem`, `TabBar`, `Tab`, `ShellContent`, `MenuItem`), `Window`, modal pages (`PushModalAsync`, Shell's modal presentation) |
| Layouts | `VerticalStackLayout`, `HorizontalStackLayout`, `StackLayout`, `Grid`, `FlexLayout`, `ScrollView`, `ContentView`, `Border`, `BoxView` |
| Text and input | `Label` (with `FormattedText` and tappable spans), `Entry`, `Editor`, `SearchBar` |
| Buttons and choices | `Button`, `ImageButton`, `CheckBox`, `RadioButton`, `Switch`, `Slider`, `Stepper`, `Picker`, `DatePicker`, `TimePicker` |
| Images and progress | `Image`, `ActivityIndicator`, `ProgressBar` |
| Lists and tables | `CollectionView`, `CarouselView`, `IndicatorView`, `ListView` and `TableView` with `TextCell`, `ImageCell`, `SwitchCell`, `EntryCell`, `ViewCell` and `ContextActions`, `RefreshView`, `SwipeView` |
| Web content | `WebView` (URL and HTML sources, navigation events, back and forward, `EvaluateJavaScriptAsync`), `HybridWebView` (MAUI's JavaScript bridge: raw messages, `InvokeDotNet`, `InvokeJavaScriptAsync`) |
| Drawing | `GraphicsView` with any `IDrawable` (images included), `Rectangle`, `RoundRectangle`, `Ellipse`, `Line`, `Polyline`, `Polygon`, `Path` |
| Menus | `FlyoutBase.ContextFlyout` with `MenuFlyout`, sub-items and separators, a page's `MenuBarItems` as a menu bar with working `KeyboardAccelerators` |
| Gestures | `TapGestureRecognizer`, `PointerGestureRecognizer`, `PanGestureRecognizer`, `PinchGestureRecognizer` (two fingers or the trackpad), `SwipeGestureRecognizer`, `LongPressGestureRecognizer`, `DragGestureRecognizer` and `DropGestureRecognizer` |
| Dialogs | `DisplayAlertAsync`, `DisplayActionSheetAsync`, `DisplayPromptAsync` |

Not there: `BlazorWebView`. It hosts Blazor inside a native web view, which a browser does not need &mdash; a Blazor app runs there as it is. Which properties of each control are mapped is listed in the [MAUI reference](Documentation/Maui.md#what-is-mapped).

It is still experimental and not a complete MAUI web platform: lists are not virtualized, layout is done by CSS rather than by MAUI's own measuring, and a few things the browser decides for itself stay with it (the user agent of a `WebView`, sites that refuse to be framed, shortcuts the browser reserves such as Ctrl+N). The full mapping, every known limit and the details behind them are in the **[MAUI reference](Documentation/Maui.md)**.


## Ooui in the Browser

Ooui has always been able to run inside the browser, because the browser tab is just another place for its messages to go. The old `Ooui.Wasm` package needed the retired mono-wasm SDK; with .NET 11 a plain `browser-wasm` build does the job:

```bash
dotnet publish PlatformSamples/BrowserWasm/BrowserWasm.csproj -c Release
cd PlatformSamples/BrowserWasm/bin/Release/net11.0/browser-wasm/publish
python -m http.server 8095      # http://localhost:8095/
```

The output is a static website: any file server or GitHub Pages can host it. The same works for MAUI apps, and that is how every sample above runs online. How the bundle boots, and the two details that differ from a server (a single thread and the boot manifest), are in **[Ooui in the browser](Documentation/WebAssembly.md)**.


## Ooui in ASP.NET Core

`Ooui.AspNetCore` hosts Ooui inside your own ASP.NET Core app instead of the built-in server. Any controller action can return an element &mdash; or a MAUI page:

```csharp
app.UseOoui ();     // serves /ooui.js and /ooui.ws, disables the built-in server

public IActionResult Index () =>
    new ElementResult (new CounterPage ().ToOouiElement (mauiContext), title: "Counter");
```

It now targets `net11.0` with the shared framework instead of the old ASP.NET Core 2.2 packages, and it learned per-browser sessions (`AddOouiUserSessions`), so the state a visitor expects to keep survives reloads and deep links. The setup, the session store and serving one page both from Kestrel and as WebAssembly are explained in **[Ooui in ASP.NET Core](Documentation/AspNetCore.md)**.


## The Many Ways to Ooui

Ooui has been broken up into several packages to increase the variety of ways that it can be used. Here are some combinations to help you decide which way is best for you.

<table>
<thead><tr><th>Ooui</th><th>Ooui.AspNetCore</th><th>Ooui.Forms</th><th>Ooui.Maui</th><th>WebAssembly</th><th></th></tr></thead>

<tr>
<td>&check;</td><td></td><td></td><td></td><td></td><td><a href="https://github.com/praeclarum/Ooui/wiki/Web-DOM-with-the-Built-in-Web-Server">Web DOM with the Built-in Web Server</a></td>
</tr>

<tr>
<td>&check;</td><td>&check;</td><td></td><td></td><td></td><td>Web DOM with ASP.NET Core</td>
</tr>

<tr>
<td>&check;</td><td></td><td></td><td></td><td>&check;</td><td><a href="Documentation/WebAssembly.md">Web DOM in the browser</a> (<code>BrowserWasm</code>)</td>
</tr>

<tr>
<td>&check;</td><td>&check;</td><td>&check;</td><td></td><td></td><td>Xamarin.Forms with ASP.NET Core</td>
</tr>

<tr>
<td>&check;</td><td></td><td>&check;</td><td></td><td></td><td>Xamarin.Forms with the built-in web server</td>
</tr>

<tr>
<td>&check;</td><td></td><td></td><td>&check;</td><td></td><td><a href="Documentation/Maui.md">MAUI with the built-in web server</a> (<code>ConsoleNet11</code>)</td>
</tr>

<tr>
<td>&check;</td><td>&check;</td><td></td><td>&check;</td><td></td><td><a href="Documentation/AspNetCore.md">MAUI with ASP.NET Core</a> (<code>AspNetCoreMaui</code>)</td>
</tr>

<tr>
<td>&check;</td><td></td><td></td><td>&check;</td><td>&check;</td><td><a href="Documentation/WebAssembly.md">MAUI in the browser</a> (<code>BrowserWasmMaui</code>, Relay, Aurora)</td>
</tr>

<tr>
<td>&check;</td><td>&check;</td><td></td><td>&check;</td><td>&check;</td><td><a href="Documentation/AspNetCore.md">One MAUI page, served by Kestrel and as WebAssembly</a> (<code>AspNetCoreMauiWasm</code>)</td>
</tr>

</table>


## The Samples

Besides the original `Samples` project, `PlatformSamples/` holds one sample per question worth asking:

| Sample | The question it answers |
| ------ | ----------------------- |
| `ConsoleNet11` | Does a MAUI page with bindings, validation and navigation run on the built-in server? |
| `BrowserWasm`, `BrowserWasmMaui` | Does it run without any server at all? |
| `AspNetCoreMvc`, `AspNetCoreMaui` | Can my ASP.NET Core app serve Ooui elements and MAUI pages? |
| `AspNetCoreMauiWasm`, `MauiDemoUi` | Can one MAUI page be served by Kestrel *and* shipped as WebAssembly? |
| `SampleApp` | Can an ordinary MAUI solution &mdash; models, services, view models, pages &mdash; run on three web backends without changes? |
| `Aurora` | How good can it look? |
| `Relay` | Does a real business app work: Shell, lists, dialogs, forms, Essentials, themes? |

Aurora and Relay are split the way real apps are split, with view models that know nothing about MAUI and MSTest suites for them. How each sample is built, what it taught the framework and how to publish the Pages site yourself is in **[The samples](Documentation/Samples.md)**.


## How it works

When the user requests a page, the page will connect to the server using a web socket. This socket is used to keep the server's in-memory model of the UI (the one you work with as a programmer) in sync with the actual UI shown to the user in their browser. This is done using a simple messaging protocol with JSON packets.

When the user clicks or otherwise interacts with the UI, those events are sent back over the web socket so that your code can deal with them.

In the case of web assembly, this same dataflow takes place. However, sockets are not used as all communication is done locally in the browser process.

MAUI simply sits on top of this. Its handlers create and update Ooui elements the way the Android handlers create Android views, so MAUI never knows it is talking to a browser &mdash; and the browser never knows it is talking to MAUI. (If you're curious how the syncing itself came to be, read the [development history](Documentation/OouiHistory.md).)

Every push is checked twice: the unit tests run the handlers against Ooui's element tree, and a Playwright script clicks, types, swipes and reloads its way through the published Relay app in Chromium.


## Contributing

Ooui is open source and I love merging PRs. Please fork away, and please obey the .editorconfig file. :-) Try to file issues for things that you want to work on *before* you start the work so that there's no duplicated effort. If you just want to help out, check out the issues and dive in!
