using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal sealed class TransformTransfer(object?[] arguments, Action<object?>? receive = null)
{
    internal object?[] Arguments { get; } = arguments;
    internal object? Result { get; private set; }

    internal void Write(object? result)
    {
        Result = result;
        receive?.Invoke(result);
    }
}

internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    internal static nuint ReadTransformArgumentsCallback =>
        (nuint)(delegate* unmanaged[Cdecl]<nint, nint, delegate* unmanaged[Cdecl]<nint, VariantData*, int>, int>)&ReadTransformArguments;
    internal static nuint WriteTransformResultCallback =>
        (nuint)(delegate* unmanaged[Cdecl]<nint, VariantData*, int>)&WriteTransformResult;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int ReadTransformArguments(nint source, nint destination, delegate* unmanaged[Cdecl]<nint, VariantData*, int> append)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var transfer = GCHandle<TransformTransfer>.FromIntPtr(source).Target!;
            foreach (var argument in transfer.Arguments)
                if (SendVariant(argument, destination, append) == 0) return 0;
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int WriteTransformResult(nint destination, VariantData* value)
    {
        using var scope = Host.EnterCallback();
        try
        {
            var result = value->Read();
            if (result is null && value->Type != '-')
                throw new NotSupportedException("A native variant cannot be represented in managed code.");
            GCHandle<TransformTransfer>.FromIntPtr(destination).Target!.Write(result);
            return 1;
        }
        catch (Exception ex) { Host.Capture(ex); return 0; }
    }
}
