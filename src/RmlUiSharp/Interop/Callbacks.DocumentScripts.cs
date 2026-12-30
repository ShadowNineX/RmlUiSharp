using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace RmlUiSharp.Interop;

internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    internal static long RegisterDocumentScriptLoader() => Native.RegisterDocumentScriptLoader(
        (nuint)(delegate* unmanaged[Cdecl]<byte*, byte*, nuint, byte*, nuint, byte*, nuint, int, int>)&LoadDocumentScript);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int LoadDocumentScript(byte* context, byte* documentUrl, nuint documentUrlSize,
        byte* path, nuint pathSize, byte* content, nuint contentSize, int line)
    {
        var ui = Host;
        using var scope = ui.EnterCallback();
        try
        {
            var script = new RmlDocumentScript(context == null ? null : Utf8(context),
                ReadScriptText(documentUrl, documentUrlSize), ReadScriptText(path, pathSize), line,
                content == null ? null : ReadScriptText(content, contentSize));
            return ui.DocumentScriptLoader!(script) ? 1 : 0;
        }
        catch (Exception ex)
        {
            ui.Capture(ex);
            // A failing managed loader has already handled this request and must not fall through.
            return 1;
        }
    }

    private static string ReadScriptText(byte* text, nuint size) =>
        Encoding.UTF8.GetString(new ReadOnlySpan<byte>(text, checked((int)size)));
}
