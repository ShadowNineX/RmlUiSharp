using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    internal static nuint DecoratorCreateCallback => (nuint)(delegate* unmanaged[Cdecl]<long, nint,
        delegate* unmanaged[Cdecl]<nint, nuint, delegate* unmanaged[Cdecl]<nint, StylePropertyData*, int>, int>, long>)&CreateDecorator;
    internal static nuint DecoratorReleaseCallback => (nuint)(delegate* unmanaged[Cdecl]<long, void>)&ReleaseDecorator;
    internal static nuint DecoratorGenerateCallback => (nuint)(delegate* unmanaged[Cdecl]<long, RmlBoxArea, float, float, float, nint,
        delegate* unmanaged[Cdecl]<nint, RmlVertex*, nuint, int*, nuint, byte*, nuint, int>, int>)&GenerateDecorator;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static long CreateDecorator(long factory, nint view,
        delegate* unmanaged[Cdecl]<nint, nuint, delegate* unmanaged[Cdecl]<nint, StylePropertyData*, int>, int> read)
    {
        using var scope = Host.EnterCallback();
        try
        {
            using var transfer = new StyleTransfer();
            if (read(view, transfer.Destination, &WriteStyleProperty) == 0) return 0;
            return Host.CreateCustomDecorator(factory, transfer.Properties.ToDictionary(p => p.Name, StringComparer.Ordinal).AsReadOnly());
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int GenerateDecorator(long token, RmlBoxArea area, float width, float height, float opacity, nint writer,
        delegate* unmanaged[Cdecl]<nint, RmlVertex*, nuint, int*, nuint, byte*, nuint, int> add)
    {
        using var scope = Host.EnterCallback();
        try
        {
            Host.GetCustomDecorator(token).GenerateGeometry(new(area, new(width, height), opacity, writer, add));
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void ReleaseDecorator(long token)
    {
        using var scope = Host.EnterCallback();
        try { Host.ReleaseCustomDecorator(token); }
        catch (Exception ex) { Host.Capture(ex); }
    }
}
