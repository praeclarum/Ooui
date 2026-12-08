import { dotnet } from './dotnet.js';

const bootConfig = await fetch('./wasm-boot.json').then(response => {
    if (!response.ok) throw new Error(`Relay could not start (${response.status}). Publish the app first.`);
    return response.json();
});
const runtime = await dotnet.withDiagnosticTracing(false).withConfig(bootConfig).create();
await runtime.runMain();
const exports = await runtime.getAssemblyExports('Relay.Ooui.Wasm');
globalThis.oouiWasm.start(exports.Relay.Ooui.Wasm.Program, 'main');
document.getElementById('loading').hidden = true;
