using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace RmlUiSharp.Interop;

internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    internal static nuint ReadDataListMapCallback => (nuint)(delegate* unmanaged[Cdecl]<nint, nint,
        delegate* unmanaged[Cdecl]<nint, byte*, double*, nuint, int>, int>)&ReadDataListMap;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ReadDataListMap(nint source, nint destination,
        delegate* unmanaged[Cdecl]<nint, byte*, double*, nuint, int> insert)
    {
        using var scope = Host.EnterCallback();
        try
        {
            foreach (var (name, samples) in GCHandle<Dictionary<string, double[]>>.FromIntPtr(source).Target!)
            {
                fixed (byte* key = Encoding.UTF8.GetBytes(name + '\0'))
                fixed (double* values = samples)
                    if (insert(destination, key, values, (nuint)samples.Length) == 0) return 0;
            }
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }
}
