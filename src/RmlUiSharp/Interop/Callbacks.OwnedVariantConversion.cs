using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace RmlUiSharp.Interop;

internal unsafe partial struct Callbacks
{
    internal static object? ConvertOwnedVariant(object source, int kind)
    {
        var input = VariantData.From(source);
        var target = new AttributeTransfer();
        using var handle = new GCHandle<AttributeTransfer>(target);
        fixed (byte* text = source is string value ? Encoding.UTF8.GetBytes(value + '\0') : null)
        {
            input.Text = text;
            var status = Native.ConvertOwnedVariant((nuint)(&input), kind,
                (nuint)GCHandle<AttributeTransfer>.ToIntPtr(handle), &CopyConvertedVariant);
            if (status < 0) throw new RmlException("Could not convert the owned RmlUi variant.");
            return status != 0 ? target.Value : null;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int CopyConvertedVariant(nint destination, nint result)
    {
        try
        {
            GCHandle<AttributeTransfer>.FromIntPtr(destination).Target!.Value = ((VariantData*)result)->Read();
            return 1;
        }
        catch { return 0; }
    }
}

internal static unsafe partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_convert_owned_variant")]
    internal static partial int ConvertOwnedVariant(nuint source, int kind, nuint destination,
        delegate* unmanaged[Cdecl]<nint, nint, int> visitor);
}
