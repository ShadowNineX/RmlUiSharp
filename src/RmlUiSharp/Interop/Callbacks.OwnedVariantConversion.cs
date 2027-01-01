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
        nint destination = GCHandle<AttributeTransfer>.ToIntPtr(handle);
        int status = source switch
        {
            RmlColorStopList stops => ConvertOwnedVariantItems(stops.Span, input, kind, destination),
            RmlBoxShadowList shadows => ConvertOwnedVariantItems<BoxShadowData>(CopyBoxShadowData(shadows), input, kind, destination),
            _ => ConvertOwnedScalar(source, input, kind, destination)
        };
        if (status < 0) throw new RmlException("Could not convert the owned RmlUi variant.");
        return status != 0 ? target.Value : null;
    }

    private static int ConvertOwnedScalar(object source, VariantData input, int kind, nint destination)
    {
        nint text = source is string value ? Marshal.StringToCoTaskMemUTF8(value) : 0;
        try
        {
            input.SetTextAddress(text);
            return ConvertOwnedVariantNative(in input, kind, destination, OwnedVariantVisitor);
        }
        finally { Marshal.FreeCoTaskMem(text); }
    }

    // The pinned items are borrowed only for the synchronous native conversion.
    private static unsafe int ConvertOwnedVariantItems<T>(ReadOnlySpan<T> items, VariantData input, int kind, nint destination) // sonda-ignore: cs/unsafe-code
        where T : unmanaged
    {
        fixed (T* pointer = items)
        {
            input.Items = pointer;
            input.ItemCount = (nuint)items.Length;
            return ConvertOwnedVariantNative(in input, kind, destination, OwnedVariantVisitor);
        }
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
