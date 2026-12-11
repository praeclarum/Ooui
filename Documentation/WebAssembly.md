# Ooui in the browser (WebAssembly)

Ooui's message protocol does not care whether the other end is a web socket or the same browser tab. This page covers the `browser-wasm` builds that replace the retired `Ooui.Wasm` package. [Back to the README](../README.md)

`PlatformSamples/BrowserWasm` runs a complete Ooui session inside the browser on `net11.0`/`browser-wasm`. It replaces the old `Ooui.Wasm` packaging, which depended on the retired mono-wasm SDK and a `mono/linker` submodule. Messages leave the .NET side through `Ooui\WebAssemblyRuntime.cs` and arrive in the page as `globalThis.oouiWasm.receiveMessages`, so the same Ooui element tree and message protocol run server-hosted or in the tab.

```bash
dotnet publish PlatformSamples/BrowserWasm/BrowserWasm.csproj -c Release
cd PlatformSamples/BrowserWasm/bin/Release/net11.0/browser-wasm/publish
python -m http.server 8095 --bind 127.0.0.1
```

Open <http://localhost:8095/>. Publish output cannot be opened via `file://`, because the runtime loads its assemblies with `fetch`.

The build generates `wasm-boot.json` next to the runtime assets: .NET 11 no longer emits a boot manifest for plain Wasm apps, so the resource list (`dotnet.native.wasm`, `dotnet.native.js`, `dotnet.runtime.js`, ICU data and the application assemblies) is written from the publish output and handed to `dotnet.withConfig` in `wwwroot/main.js`. The `PruneWasmPublishOutput` target drops the native build inputs (`.a`, `.c`, `.h`, maps and symbols) that the runtime pack copies to `publish`.

## MAUI in the browser

`PlatformSamples/BrowserWasmMaui` runs a real MAUI 11 application inside the tab: the same `MauiApp`, pages and handlers that the server samples use, executing on `browser-wasm` with the DOM as the platform view.

```bash
dotnet publish PlatformSamples/BrowserWasmMaui/BrowserWasmMaui.csproj -c Release
cd PlatformSamples/BrowserWasmMaui/bin/Release/net11.0/browser-wasm/publish
python -m http.server 8097 --bind 127.0.0.1
```

Startup mirrors the server version. `Main` builds the app, calls `app.Publish("/")` and returns; there is no `Thread.Sleep(Timeout.Infinite)`, because the .NET runtime keeps running after `runMain` resolves and the page drives it through `globalThis.oouiWasm`.

The browser runtime is single-threaded, so `OouiDispatcher` checks `RuntimeFeature.IsMultithreadingSupported` and executes work inline instead of starting a dispatcher thread. On a server nothing changes; under Wasm this check is the difference between a running page and `PlatformNotSupportedException`.
