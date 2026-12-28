using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using unsafe WriteViewMutation = delegate* unmanaged[Cdecl]<nint, int, byte*, byte*, int, int>;
using unsafe WriteBytes = delegate* unmanaged[Cdecl]<nint, byte*, nuint, int>;

namespace RmlUiSharp.Interop;

// Core borrows the Cdecl function pointers for the session. Copy event and variant data
// during each callback and pin outgoing strings only until the native writer returns.
internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    internal static nuint DataViewCreateCallback =>
        (nuint)(delegate* unmanaged[Cdecl]<ulong, byte*, byte*, byte*, byte*, ulong>)&CreateDataView;
    internal static nuint DataControllerCreateCallback =>
        (nuint)(delegate* unmanaged[Cdecl]<ulong, byte*, byte*, byte*, byte*, ulong>)&CreateDataController;
    internal static nuint DataViewReleaseCallback => (nuint)(delegate* unmanaged[Cdecl]<ulong, void>)&ReleaseDataView;
    internal static nuint StructuralViewCreateCallback =>
        (nuint)(delegate* unmanaged[Cdecl]<ulong, byte*, byte*, byte*, byte*, ulong>)&CreateStructuralView;
    internal static nuint StructuralViewReleaseCallback =>
        (nuint)(delegate* unmanaged[Cdecl]<ulong, void>)&ReleaseStructuralView;
    internal static nuint StructuralViewUpdateCallback =>
        (nuint)(delegate* unmanaged[Cdecl]<ulong, VariantData*, nint, WriteBytes, int>)&UpdateStructuralView;
    internal static nuint DataControllerReleaseCallback => (nuint)(delegate* unmanaged[Cdecl]<ulong, void>)&ReleaseDataController;
    internal static nuint DataViewUpdateCallback =>
        (nuint)(delegate* unmanaged[Cdecl]<ulong, VariantData*, nint, WriteViewMutation, int>)&UpdateDataView;
    internal static nuint DataControllerProcessCallback => (nuint)(delegate* unmanaged[Cdecl]<ulong, EventData*, VariantData*, nint,
        delegate* unmanaged[Cdecl]<nint, VariantData*, int>, int>)&ProcessDataController;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static ulong CreateDataView(ulong registration, byte* expression, byte* modifier, byte* tag, byte* id)
    {
        using var scope = Host.EnterCallback();
        try { return Host.CreateDataView(registration, new(Utf8(expression), Utf8(modifier), Utf8(tag), Utf8(id))); }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static ulong CreateDataController(ulong registration, byte* address, byte* eventName, byte* tag, byte* id)
    {
        using var scope = Host.EnterCallback();
        try { return Host.CreateDataController(registration, new(Utf8(address), Utf8(eventName), Utf8(tag), Utf8(id))); }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void ReleaseDataView(ulong token)
    {
        using var scope = Host.EnterCallback();
        try { Host.ReleaseDataView(token); }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static ulong CreateStructuralView(ulong registration, byte* expression, byte* tag, byte* id, byte* innerRml)
    {
        using var scope = Host.EnterCallback();
        try { return Host.CreateStructuralView(registration, new(Utf8(expression), Utf8(tag), Utf8(id), Utf8(innerRml))); }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void ReleaseStructuralView(ulong token)
    {
        using var scope = Host.EnterCallback();
        try { Host.ReleaseStructuralView(token); }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int UpdateStructuralView(ulong token, VariantData* value, nint destination, WriteBytes write)
    {
        using var scope = Host.EnterCallback();
        try
        {
            if (Host.UpdateStructuralView(token, value->Read()) is not { } markup) return 0;
            return Send(markup, destination, write);
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void ReleaseDataController(ulong token)
    {
        using var scope = Host.EnterCallback();
        try { Host.ReleaseDataController(token); }
        catch (Exception ex) { Host.Capture(ex, discardDeferredEvents: true); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int UpdateDataView(ulong token, VariantData* value, nint destination, WriteViewMutation write)
    {
        using var scope = Host.EnterCallback();
        try
        {
            if (Host.UpdateDataView(token, value->Read()) is not { } mutation) return 0;
            byte[] name = Encoding.UTF8.GetBytes(mutation.Name + '\0');
            byte[] text = Encoding.UTF8.GetBytes(mutation.Text + '\0');
            fixed (byte* nameData = name)
            fixed (byte* textData = text)
            {
                if (write(destination, (int)mutation.Kind, nameData, textData, mutation.Enabled ? 1 : 0) != 0) return 1;
            }
            throw new RmlException("RmlUi rejected the data view mutation.");
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ProcessDataController(ulong token, EventData* eventData, VariantData* value, nint destination,
        delegate* unmanaged[Cdecl]<nint, VariantData*, int> assign)
    {
        using var scope = Host.EnterCallback();
        try
        {
            if (Host.ProcessDataController(token, Snapshot(eventData), value->Read()) is not { } replacement) return 0;
            if (SendVariant(replacement, destination, assign) != 0) return 1;
            throw new RmlException("RmlUi rejected the data controller's replacement value.");
        }
        catch (Exception ex) { Host.Capture(ex, discardDeferredEvents: true); return 0; }
    }
}
