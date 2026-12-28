using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace RmlUiSharp.Interop;

// The native URL snapshot transfers borrowed C strings through synchronous Cdecl callbacks.
internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    private sealed class UrlTransfer
    {
        internal RmlUrlParts? Parts { get; set; }
        internal Dictionary<string, string> Parameters { get; } = new(StringComparer.Ordinal);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ResourceUrlData
    {
        internal byte* Protocol, Login, Password, Host, Path, FileName, Extension, PathedFileName;
        internal int Port;
    }

    internal static RmlUrl? SnapshotUrl(RmlUi ui, string value)
    {
        var transfer = new UrlTransfer();
        using var handle = new GCHandle<UrlTransfer>(transfer);
        var destination = (nuint)GCHandle<UrlTransfer>.ToIntPtr(handle);
        var result = ui.Check(Native.ParseResourceUrl(value, destination,
            (nuint)(delegate* unmanaged[Cdecl]<nint, ResourceUrlData*, int>)&WriteResourceUrl,
            (nuint)(delegate* unmanaged[Cdecl]<nint, byte*, nuint, byte*, nuint, int>)&WriteResourceUrlParameter));
        if (result == 0) return null;
        var parts = transfer.Parts ?? throw new InvalidOperationException("The native resource URL did not provide its components.");
        return new(value, parts, transfer.Parameters);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int WriteResourceUrl(nint destination, ResourceUrlData* data)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var transfer = GCHandle<UrlTransfer>.FromIntPtr(destination).Target!;
            transfer.Parts = new(Utf8(data->Protocol), Utf8(data->Login), Utf8(data->Password), Utf8(data->Host),
                Utf8(data->Path), Utf8(data->FileName), Utf8(data->Extension), Utf8(data->PathedFileName), data->Port);
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int WriteResourceUrlParameter(nint destination, byte* key, nuint keySize, byte* value, nuint valueSize)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var transfer = GCHandle<UrlTransfer>.FromIntPtr(destination).Target!;
            var name = RmlUrl.StrictUtf8.GetString(new ReadOnlySpan<byte>(key, checked((int)keySize)));
            var text = RmlUrl.StrictUtf8.GetString(new ReadOnlySpan<byte>(value, checked((int)valueSize)));
            transfer.Parameters.Add(name, text);
            return 1;
        }
        catch (DecoderFallbackException) { return 0; }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }
}
