using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace RmlUiSharp.Interop;

// Copies borrowed C ABI pointers into values owned by the managed callbacks.
internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    [StructLayout(LayoutKind.Sequential)]
    private struct EventInstanceData
    {
        public byte* Type;
        public byte* TargetId;
        public byte* TargetTag;
        public VariantData* Parameters;
        public nuint Count;
        public int Id;
        public int Interruptible;
        public int Custom;

        public readonly RmlEventInstanceInfo Snapshot() => new(Utf8(Type), Id, Utf8(TargetId), Utf8(TargetTag),
            Interruptible != 0, Custom != 0, SnapshotDictionary(Parameters, Count));
    }

    internal static nuint ContextInstanceCreateCallback =>
        (nuint)(delegate* unmanaged[Cdecl]<byte*, int, ulong*, int>)&CreateContextInstance;
    internal static nuint EventInstanceCreateCallback =>
        (nuint)(delegate* unmanaged[Cdecl]<EventInstanceData*, nint, delegate* unmanaged[Cdecl]<nint, VariantData*, int>, ulong*, int>)&CreateEventInstance;
    internal static nuint ContextInstanceReleaseCallback =>
        (nuint)(delegate* unmanaged[Cdecl]<ulong, void>)&ReleaseContextInstance;
    internal static nuint EventInstanceReleaseCallback =>
        (nuint)(delegate* unmanaged[Cdecl]<ulong, void>)&ReleaseEventInstance;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int CreateContextInstance(byte* name, int hasTextInput, ulong* token)
    {
        using var scope = Host.EnterCallback();
        Action? release = null;
        try
        {
            release = Host.InstanceContext(new(Utf8(name), hasTextInput != 0));
            *token = Host.TrackNativeInstanceRelease(release);
            return 1;
        }
        catch (Exception ex) { CaptureInstanceFailure(ex, release); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int CreateEventInstance(EventInstanceData* data, nint destination,
        delegate* unmanaged[Cdecl]<nint, VariantData*, int> insert, ulong* token)
    {
        using var scope = Host.EnterCallback();
        RmlEventInstancePlan? plan = null;
        try
        {
            plan = Host.InstanceEvent(data->Snapshot());
            if (plan is null) return 0;
            if (plan.ParameterOverrides is { Count: > 0 } updates) ApplyEventOverrides(updates, destination, insert);
            *token = Host.TrackNativeInstanceRelease(plan.Release);
            return 1;
        }
        catch (Exception ex) { CaptureInstanceFailure(ex, plan?.Release, discardDeferredEvents: true); return 0; }
    }

    private static void ApplyEventOverrides(IReadOnlyDictionary<string, object?> updates, nint destination,
        delegate* unmanaged[Cdecl]<nint, VariantData*, int> insert)
    {
        if (destination == 0) throw new InvalidOperationException("Only custom event parameters can be overridden.");
        foreach (var (name, value) in updates)
        {
            if (name is "mouse_x" or "mouse_y")
                throw new InvalidOperationException("Mouse coordinates are reserved for native event dispatch.");
            var item = VariantData.From(value);
            fixed (byte* key = Encoding.UTF8.GetBytes(RmlUi.Name(name) + '\0'))
            {
                item.Name = key;
                if (SendVariant(value, item, destination, insert) == 0)
                    throw new InvalidOperationException("Could not transfer the event parameter override.");
            }
        }
    }

    private static void CaptureInstanceFailure(Exception error, Action? release, bool discardDeferredEvents = false)
    {
        Host.Capture(error, discardDeferredEvents);
        try { release?.Invoke(); }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void ReleaseContextInstance(ulong token) => ReleaseNativeInstance(token, discardDeferredEvents: false);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void ReleaseEventInstance(ulong token) => ReleaseNativeInstance(token, discardDeferredEvents: true);

    private static void ReleaseNativeInstance(ulong token, bool discardDeferredEvents)
    {
        using var scope = Host.EnterCallback();
        try { Host.ReleaseNativeInstance(token); }
        catch (Exception ex) { Host.Capture(ex, discardDeferredEvents); }
    }
}
