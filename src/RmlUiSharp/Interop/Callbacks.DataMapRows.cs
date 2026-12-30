using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Rows = System.Collections.Generic.List<System.Collections.Generic.IReadOnlyDictionary<string, object?>>;

namespace RmlUiSharp.Interop;

internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    internal static nuint ReadDataMapRowsCallback => (nuint)(delegate* unmanaged[Cdecl]<nint, nint,
        delegate* unmanaged[Cdecl]<nint, int>, delegate* unmanaged[Cdecl]<nint, VariantData*, int>, int>)&ReadDataMapRows;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ReadDataMapRows(nint source, nint destination, delegate* unmanaged[Cdecl]<nint, int> beginRow,
        delegate* unmanaged[Cdecl]<nint, VariantData*, int> insert)
    {
        using var scope = Host.EnterCallback();
        try
        {
            foreach (var row in GCHandle<Rows>.FromIntPtr(source).Target!)
                if (beginRow(destination) == 0 || SendDictionaryEntries(row, destination, insert) == 0) return 0;
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }
}
