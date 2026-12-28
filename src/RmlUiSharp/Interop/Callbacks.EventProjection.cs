using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Parameters = System.Collections.Generic.IReadOnlyDictionary<string, object?>;

namespace RmlUiSharp.Interop;

// The native event and its parameters are borrowed for a single Cdecl callback.
internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    internal static RmlEvent ProjectEvent(RmlUi ui, long target, long current, string type, RmlEventPhase phase, Parameters parameters)
    {
        var result = new StrongBox<RmlEvent?>();
        using var source = new GCHandle<Parameters>(parameters);
        using var destination = new GCHandle<StrongBox<RmlEvent?>>(result);
        ui.Check(Native.ProjectEvent(target, current, type, phase,
            (nuint)GCHandle<Parameters>.ToIntPtr(source), (nuint)GCHandle<StrongBox<RmlEvent?>>.ToIntPtr(destination),
            (nuint)(delegate* unmanaged[Cdecl]<nint, EventData*, int>)&WriteProjectedEvent));
        return result.Value ?? throw new RmlException("RmlUi did not return a projected event snapshot.");
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int WriteProjectedEvent(nint destination, EventData* data)
    {
        using var scope = Host.EnterCallback();
        try
        {
            GCHandle<StrongBox<RmlEvent?>>.FromIntPtr(destination).Target!.Value = Snapshot(data);
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }
}
