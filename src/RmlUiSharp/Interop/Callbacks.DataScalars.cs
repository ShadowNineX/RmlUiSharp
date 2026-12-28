using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    internal static nuint ReadScalarCallback =>
        (nuint)(delegate* unmanaged[Cdecl]<long, nint, delegate* unmanaged[Cdecl]<nint, VariantData*, int>, int>)&ReadScalar;
    internal static nuint WriteScalarCallback => (nuint)(delegate* unmanaged[Cdecl]<long, VariantData*, int>)&WriteScalar;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ReadScalar(long token, nint destination, delegate* unmanaged[Cdecl]<nint, VariantData*, int> assign)
    {
        using var scope = Host.EnterCallback();
        try { return SendVariant(Host.ScalarSlots[token].Get(), destination, assign); }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int WriteScalar(long token, VariantData* value)
    {
        using var scope = Host.EnterCallback();
        try { return Host.ScalarSlots[token].Set?.Invoke(value->Read()) == true ? 1 : 0; }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }
}
