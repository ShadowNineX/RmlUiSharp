using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal partial struct Callbacks
{
    internal static object? ConvertOwnedVariant(object source, int kind)
    {
        var input = VariantData.From(source);
        var target = new AttributeTransfer();
        using var handle = new GCHandle<AttributeTransfer>(target);
        nint text = source is string value ? Marshal.StringToCoTaskMemUTF8(value) : 0;
        try
        {
            input.SetTextAddress(text);
            var status = ConvertOwnedVariantNative(in input, kind,
                GCHandle<AttributeTransfer>.ToIntPtr(handle), OwnedVariantVisitor);
            if (status < 0) throw new RmlException("Could not convert the owned RmlUi variant.");
            return status != 0 ? target.Value : null;
        }
        finally { Marshal.FreeCoTaskMem(text); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int CopyConvertedVariant(nint destination, nint result)
    {
        try
        {
            GCHandle<AttributeTransfer>.FromIntPtr(destination).Target!.Value = Marshal.PtrToStructure<VariantData>(result).Read();
            return 1;
        }
        catch { return 0; }
    }

    [LibraryImport(Native.Library, EntryPoint = "rml_convert_owned_variant")]
    private static partial int ConvertOwnedVariantNative(in VariantData source, int kind, nint destination, nint visitor);
}
