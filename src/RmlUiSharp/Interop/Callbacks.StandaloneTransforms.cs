using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal sealed class TransformTransfer(object?[] arguments, Action<object?>? receive = null, bool isDataVariableWrite = false)
{
    internal object?[] Arguments { get; } = arguments;
    internal bool IsDataVariableWrite { get; } = isDataVariableWrite;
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
            for (int i = 0; i < transfer.Arguments.Length; ++i)
            {
                var argument = transfer.Arguments[i];
                var wire = VariantData.From(argument);
                if (transfer.IsDataVariableWrite && i == transfer.Arguments.Length - 1 && argument is string text)
                {
                    // Report loss of UTF-16 data separately without changing the existing managed binding conversion.
                    try { RmlUi.Utf8Text(text); }
                    catch (System.Text.EncoderFallbackException) { wire.Integer = 1; }
                }
                if (SendVariant(argument, wire, destination, append) == 0) return 0;
            }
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
