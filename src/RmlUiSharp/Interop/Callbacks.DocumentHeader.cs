using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using unsafe WriteHeaderResource = delegate* unmanaged[Cdecl]<nint, int, byte*, nuint, byte*, nuint, int, int>;

namespace RmlUiSharp.Interop;

internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    internal static nuint DocumentHeaderReadCallback =>
        (nuint)(delegate* unmanaged[Cdecl]<nuint, nint, WriteHeaderResource, int>)&ReadDocumentHeader;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ReadDocumentHeader(nuint source, nint destination, WriteHeaderResource write)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var header = (RmlDocumentHeader)GCHandle.FromIntPtr((nint)source).Target!;
            foreach (string path in header.TemplateResources)
                if (!WriteDocumentResource(destination, write, 0, path, "", 0)) return 0;
            foreach (var sheet in header.StyleSheets)
                if (!WriteDocumentResource(destination, write, 1, sheet.Path ?? header.SourceUrl,
                    sheet.Content ?? "", sheet.SourceLine)) return 0;
            foreach (var script in header.Scripts)
                if (!WriteDocumentResource(destination, write, 2, script.Path ?? header.SourceUrl,
                    script.Content ?? "", script.SourceLine)) return 0;
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    private static bool WriteDocumentResource(nint destination, WriteHeaderResource write, int kind, string path,
        string content, int sourceLine)
    {
        byte[] pathBytes = Encoding.UTF8.GetBytes(path);
        byte[] contentBytes = Encoding.UTF8.GetBytes(content);
        fixed (byte* pathData = pathBytes)
        fixed (byte* contentData = contentBytes)
            return write(destination, kind, pathData, (nuint)pathBytes.Length, contentData,
                (nuint)contentBytes.Length, sourceLine) == 1;
    }
}
