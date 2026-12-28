using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using unsafe WriteBytes = delegate* unmanaged[Cdecl]<nint, byte*, nuint, int>;

namespace RmlUiSharp.Interop;

// Borrowed byte spans are pinned only during the synchronous copy into the native string.
internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int LoadFile(byte* path, nint destination, WriteBytes write)
    {
        using var scope = Host.EnterCallback();
        try
        {
            if (!Host.FileSystem!.TryLoadFile(Utf8(path), out var contents)) return 0;
            var bytes = contents.Span;
            fixed (byte* data = bytes)
                if (write(destination, data, (nuint)bytes.Length) == 0) throw new OutOfMemoryException();
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }
}
