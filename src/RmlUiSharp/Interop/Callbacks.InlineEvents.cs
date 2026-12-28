using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

// Borrowed C ABI pointers are copied into managed snapshots before the callbacks return.
internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    private enum InlineEventNotification { Release, Attach, Detach }

    internal static nuint InlineEventCreateCallback =>
        (nuint)(delegate* unmanaged[Cdecl]<byte*, byte*, byte*, ulong>)&CreateInlineEventListener;
    internal static nuint InlineEventNotifyCallback =>
        (nuint)(delegate* unmanaged[Cdecl]<ulong, InlineEventNotification, void>)&NotifyInlineEventListener;
    internal static nuint InlineEventProcessCallback =>
        (nuint)(delegate* unmanaged[Cdecl]<ulong, EventData*, int>)&ProcessInlineEventListener;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static ulong CreateInlineEventListener(byte* value, byte* tag, byte* id)
    {
        using var scope = Host.EnterCallback();
        try { return Host.CreateInlineEventListener(new(Utf8(value), Utf8(tag), Utf8(id))); }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void NotifyInlineEventListener(ulong token, InlineEventNotification notification)
    {
        using var scope = Host.EnterCallback();
        try
        {
            if (notification == InlineEventNotification.Attach)
                Host.AttachInlineEventListener(token);
            else
                Host.ReleaseInlineEventListener(token, notification == InlineEventNotification.Detach);
        }
        catch (Exception ex) { Host.Capture(ex); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ProcessInlineEventListener(ulong token, EventData* data)
    {
        using var scope = Host.EnterCallback();
        try { return (int)Host.ProcessInlineEvent(token, Snapshot(data)); }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }
}
