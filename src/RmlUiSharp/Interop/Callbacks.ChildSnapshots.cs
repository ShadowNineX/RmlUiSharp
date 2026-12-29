using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    internal static RmlElementChildSnapshot? ReadChildSnapshot(RmlUi ui, long id, int index, bool includeNonDom)
    {
        var result = new StrongBox<RmlElementChildSnapshot?>();
        using var destination = new GCHandle<StrongBox<RmlElementChildSnapshot?>>(result);
        ui.Check(Native.ElementChildSnapshot(id, index, includeNonDom,
            (nuint)GCHandle<StrongBox<RmlElementChildSnapshot?>>.ToIntPtr(destination),
            (nuint)(delegate* unmanaged[Cdecl]<nint, byte*, byte*, int, int>)&WriteChildSnapshot));
        return result.Value;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int WriteChildSnapshot(nint destination, byte* tag, byte* id, int isDomChild)
    {
        using var scope = Host.EnterCallback();
        try
        {
            GCHandle<StrongBox<RmlElementChildSnapshot?>>.FromIntPtr(destination).Target!.Value =
                new RmlElementChildSnapshot(Utf8(tag), Utf8(id), isDomChild != 0);
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }
}
