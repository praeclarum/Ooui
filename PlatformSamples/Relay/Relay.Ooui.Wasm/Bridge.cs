using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;

namespace Relay.Ooui.Wasm;

[SupportedOSPlatform("browser")]
static partial class Bridge
{
    [JSImport("globalThis.oouiWasm.receiveMessages")]
    public static partial void SendMessages(string sessionId, string json);
}
