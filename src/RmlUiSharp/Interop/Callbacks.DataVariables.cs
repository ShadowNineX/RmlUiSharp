using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

// The synchronous native visitor borrows RmlUi's validated variable names.
internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    private static nuint DataVariableKindVisitor =>
        (nuint)(delegate* unmanaged[Cdecl]<nint, byte*, RmlDataVariableKind, int>)&WriteDataVariableKind;

    internal static IReadOnlyDictionary<string, RmlDataVariableKind> DataVariableKindsSnapshot(RmlUi ui, long modelId)
    {
        var kinds = new Dictionary<string, RmlDataVariableKind>(StringComparer.Ordinal);
        using var handle = new GCHandle<Dictionary<string, RmlDataVariableKind>>(kinds);
        var destination = (nuint)GCHandle<Dictionary<string, RmlDataVariableKind>>.ToIntPtr(handle);
        ui.Check(Native.SnapshotDataVariableKinds(modelId, destination, DataVariableKindVisitor));
        return new ReadOnlyDictionary<string, RmlDataVariableKind>(kinds);
    }

    internal static IReadOnlyDictionary<string, RmlDataVariableKind>? DataVariableKindsSnapshot(
        RmlUi ui, string contextName, string modelName)
    {
        var kinds = new Dictionary<string, RmlDataVariableKind>(StringComparer.Ordinal);
        using var handle = new GCHandle<Dictionary<string, RmlDataVariableKind>>(kinds);
        var destination = (nuint)GCHandle<Dictionary<string, RmlDataVariableKind>>.ToIntPtr(handle);
        return ui.Check(Native.SnapshotNamedDataVariableKinds(contextName, modelName, destination, DataVariableKindVisitor)) == 0
            ? null : new ReadOnlyDictionary<string, RmlDataVariableKind>(kinds);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int WriteDataVariableKind(nint destination, byte* name, RmlDataVariableKind kind)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var kinds = GCHandle<Dictionary<string, RmlDataVariableKind>>.FromIntPtr(destination).Target!;
            kinds.Add(Utf8(name), kind);
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }
}
