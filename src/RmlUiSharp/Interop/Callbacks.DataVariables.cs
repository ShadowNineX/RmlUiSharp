using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

// The synchronous native visitor borrows RmlUi's validated variable names.
internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    internal static IReadOnlyDictionary<string, RmlDataVariableKind> DataVariableKindsSnapshot(RmlUi ui, long modelId)
    {
        var kinds = new Dictionary<string, RmlDataVariableKind>(StringComparer.Ordinal);
        using var handle = new GCHandle<Dictionary<string, RmlDataVariableKind>>(kinds);
        var destination = (nuint)GCHandle<Dictionary<string, RmlDataVariableKind>>.ToIntPtr(handle);
        var visitor = (nuint)(delegate* unmanaged[Cdecl]<nint, byte*, RmlDataVariableKind, int>)&WriteDataVariableKind;
        ui.Check(Native.SnapshotDataVariableKinds(modelId, destination, visitor));
        return new ReadOnlyDictionary<string, RmlDataVariableKind>(kinds);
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
