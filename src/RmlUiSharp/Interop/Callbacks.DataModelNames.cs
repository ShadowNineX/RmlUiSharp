using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace RmlUiSharp.Interop;

// The synchronous native visitor borrows UTF-8 bytes for each name.
internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    private static readonly UTF8Encoding DataModelNameEncoding = new(false, true);

    internal static IReadOnlyList<string> DataModelNamesSnapshot(RmlUi ui, string contextName)
    {
        var names = new List<string>();
        using var handle = new GCHandle<List<string>>(names);
        var destination = (nuint)GCHandle<List<string>>.ToIntPtr(handle);
        var visitor = (nuint)(delegate* unmanaged[Cdecl]<nint, byte*, nuint, int>)&WriteDataModelName;
        ui.Check(Native.SnapshotDataModelNames(contextName, destination, visitor));
        names.Sort(StringComparer.Ordinal);
        return names.AsReadOnly();
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int WriteDataModelName(nint destination, byte* text, nuint length)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var names = GCHandle<List<string>>.FromIntPtr(destination).Target!;
            names.Add(DataModelNameEncoding.GetString(new ReadOnlySpan<byte>(text, checked((int)length))));
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }
}
