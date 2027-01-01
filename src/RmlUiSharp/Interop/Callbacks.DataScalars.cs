using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    internal static nuint ReadScalarCallback =>
        (nuint)(delegate* unmanaged[Cdecl]<long, nint, delegate* unmanaged[Cdecl]<nint, VariantData*, int>, int>)&ReadScalar;
    internal static nuint WriteScalarCallback => (nuint)(delegate* unmanaged[Cdecl]<long, VariantData*, int>)&WriteScalar;
    internal static nuint ReadIndexedScalarCallback =>
        (nuint)(delegate* unmanaged[Cdecl]<long, int, nint, delegate* unmanaged[Cdecl]<nint, VariantData*, int>, int>)&ReadIndexedScalar;
    internal static nuint WriteIndexedScalarCallback =>
        (nuint)(delegate* unmanaged[Cdecl]<long, int, VariantData*, int>)&WriteIndexedScalar;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ReadScalar(long token, nint destination, delegate* unmanaged[Cdecl]<nint, VariantData*, int> assign)
    {
        using var scope = Host.EnterCallback();
        try { return Host.ScalarSlots[token].Get is { } get ? SendVariant(get(), destination, assign) : 0; }
        catch (Exception ex) { Host.Capture(ex, discardDeferredEvents: true); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int WriteScalar(long token, VariantData* value)
    {
        using var scope = Host.EnterCallback();
        try { return Host.ScalarSlots[token].Set?.Invoke(value->Read()) == true ? 1 : 0; }
        catch (Exception ex) { Host.Capture(ex, discardDeferredEvents: true); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ReadIndexedScalar(long token, int index, nint destination, delegate* unmanaged[Cdecl]<nint, VariantData*, int> assign)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var slot = Host.IndexedScalarSlots[token];
            return slot.CanRead?.Invoke(index) == false ? 0 : SendVariant(slot.Get(index), destination, assign);
        }
        catch (Exception ex) { Host.Capture(ex, discardDeferredEvents: true); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int WriteIndexedScalar(long token, int index, VariantData* value)
    {
        using var scope = Host.EnterCallback();
        try { return Host.IndexedScalarSlots[token].Set!.Invoke(index, value->Read()) ? 1 : 0; }
        catch (Exception ex) { Host.Capture(ex, discardDeferredEvents: true); return 0; }
    }
}
