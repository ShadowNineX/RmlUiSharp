using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Snapshot = System.Collections.Generic.List<RmlUiSharp.DataSnapshot.Node>;

namespace RmlUiSharp.Interop;

internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    // SendVariant uses the common value-only visitor. This stack adaptor adds the node's address metadata.
    private struct SnapshotNodeSink
    {
        internal nint Destination;
        internal int Parent;
        internal RmlDataVariableKind Kind;
        internal delegate* unmanaged[Cdecl]<nint, int, RmlDataVariableKind, VariantData*, int> Append;
        internal delegate* unmanaged[Cdecl]<nint, int, RmlDataVariableKind, VariantData*, long, int, int> AppendLive;
        internal long Slot;
        internal int Writable;
    }

    internal static nuint ReadDataSnapshotCallback => (nuint)(delegate* unmanaged[Cdecl]<nint, nint,
        delegate* unmanaged[Cdecl]<nint, int, RmlDataVariableKind, VariantData*, int>, int>)&ReadDataSnapshot;
    internal static nuint ReadLiveDataSnapshotCallback => (nuint)(delegate* unmanaged[Cdecl]<nint, nint,
        delegate* unmanaged[Cdecl]<nint, int, RmlDataVariableKind, VariantData*, long, int, int>, int>)&ReadLiveDataSnapshot;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ReadDataSnapshot(nint source, nint destination,
        delegate* unmanaged[Cdecl]<nint, int, RmlDataVariableKind, VariantData*, int> append) =>
        SendDataSnapshot(source, destination, append, null);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ReadLiveDataSnapshot(nint source, nint destination,
        delegate* unmanaged[Cdecl]<nint, int, RmlDataVariableKind, VariantData*, long, int, int> append) =>
        SendDataSnapshot(source, destination, null, append);

    private static int SendDataSnapshot(nint source, nint destination,
        delegate* unmanaged[Cdecl]<nint, int, RmlDataVariableKind, VariantData*, int> append,
        delegate* unmanaged[Cdecl]<nint, int, RmlDataVariableKind, VariantData*, long, int, int> appendLive)
    {
        using var scope = Host.EnterCallback();
        try
        {
            foreach (var node in GCHandle<Snapshot>.FromIntPtr(source).Target!)
            {
                var leaf = node.Value as RmlDataTreeLeaf;
                var value = leaf is null ? node.Value : null;
                var variant = VariantData.From(value);
                var sink = new SnapshotNodeSink
                {
                    Destination = destination, Parent = node.Parent, Kind = node.Kind, Append = append,
                    AppendLive = appendLive, Slot = node.Slot, Writable = leaf?.TrySet is null ? 0 : 1
                };
                fixed (byte* name = node.Name is { } member ? Encoding.UTF8.GetBytes(member + '\0') : null)
                {
                    variant.Name = name;
                    if (SendVariant(value, variant, (nint)(&sink), &AppendSnapshotNode) == 0) return 0;
                }
            }
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int AppendSnapshotNode(nint destination, VariantData* variant)
    {
        var sink = (SnapshotNodeSink*)destination;
        return sink->AppendLive != null
            ? sink->AppendLive(sink->Destination, sink->Parent, sink->Kind, variant, sink->Slot, sink->Writable)
            : sink->Append(sink->Destination, sink->Parent, sink->Kind, variant);
    }
}
