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
    }

    internal static nuint ReadDataSnapshotCallback => (nuint)(delegate* unmanaged[Cdecl]<nint, nint,
        delegate* unmanaged[Cdecl]<nint, int, RmlDataVariableKind, VariantData*, int>, int>)&ReadDataSnapshot;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ReadDataSnapshot(nint source, nint destination,
        delegate* unmanaged[Cdecl]<nint, int, RmlDataVariableKind, VariantData*, int> append)
    {
        using var scope = Host.EnterCallback();
        try
        {
            foreach (var node in GCHandle<Snapshot>.FromIntPtr(source).Target!)
            {
                var variant = VariantData.From(node.Value);
                var sink = new SnapshotNodeSink { Destination = destination, Parent = node.Parent, Kind = node.Kind, Append = append };
                fixed (byte* name = node.Name is { } member ? Encoding.UTF8.GetBytes(member + '\0') : null)
                {
                    variant.Name = name;
                    if (SendVariant(node.Value, variant, (nint)(&sink), &AppendSnapshotNode) == 0) return 0;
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
        return sink->Append(sink->Destination, sink->Parent, sink->Kind, variant);
    }
}
