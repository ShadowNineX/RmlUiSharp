using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    private enum DynamicTreeOperation { Find, Size, Read, Write, Reflect }

    [StructLayout(LayoutKind.Sequential)]
    private struct DynamicTreePathEntry
    {
        internal byte* Name;
        internal int Index;
    }

    internal static nuint AccessDynamicDataTreeCallback => (nuint)(delegate* unmanaged[Cdecl]<long, DynamicTreePathEntry*,
        int, DynamicTreeOperation, VariantData*, nint, delegate* unmanaged[Cdecl]<nint, VariantData*, int>, long>)&AccessDynamicDataTree;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static long AccessDynamicDataTree(long token, DynamicTreePathEntry* path, int length, DynamicTreeOperation operation,
        VariantData* input, nint destination, delegate* unmanaged[Cdecl]<nint, VariantData*, int> send)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var node = ResolveDynamicDataTree(Host.DynamicDataTrees[token], new(path, length));
            return operation switch
            {
                DynamicTreeOperation.Find => node switch
                {
                    RmlDataTreeLeaf => (int)RmlDataVariableKind.Scalar + 1,
                    RmlDataTreeArray => (int)RmlDataVariableKind.Array + 1,
                    RmlDataTreeObject => (int)RmlDataVariableKind.Struct + 1,
                    _ => 0
                },
                DynamicTreeOperation.Size when node is RmlDataTreeArray array => (long)array.Count() + 1,
                DynamicTreeOperation.Read when node is RmlDataTreeLeaf leaf => SendVariant(leaf.Read(), destination, send),
                DynamicTreeOperation.Write when node is RmlDataTreeLeaf leaf && leaf.TrySet is { } set => set(input->Read()) ? 1 : 0,
                DynamicTreeOperation.Reflect when node is RmlDataTreeObject structure => SendDynamicMemberNames(structure, destination, send),
                _ => 0
            };
        }
        catch (Exception ex) { Host.Capture(ex, discardDeferredEvents: true); return 0; }
    }

    private static RmlDataTreeNode? ResolveDynamicDataTree(RmlDataTreeNode root, ReadOnlySpan<DynamicTreePathEntry> path)
    {
        RmlDataTreeNode? current = root;
        foreach (var entry in path)
        {
            current = current switch
            {
                RmlDataTreeArray array when entry.Index >= 0 && entry.Index < array.Count() => array.GetChild(entry.Index),
                RmlDataTreeObject structure when entry.Name != null => structure.GetChild(Utf8(entry.Name)),
                _ => null
            };
            if (current is null) break;
        }
        return current;
    }

    private static int SendDynamicMemberNames(RmlDataTreeObject structure, nint destination,
        delegate* unmanaged[Cdecl]<nint, VariantData*, int> send)
    {
        var names = structure.GetNames();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in names)
        {
            if (!DataSnapshot.IsMemberName(name) || !seen.Add(name))
                throw new InvalidOperationException("A dynamic data tree returned an invalid or duplicate member name.");
            if (SendVariant(name, destination, send) == 0)
                throw new InvalidOperationException("Could not transfer dynamic data tree member names.");
        }
        return 1;
    }
}
