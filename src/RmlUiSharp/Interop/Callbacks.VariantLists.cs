using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

// Native list handles and copy callbacks are borrowed only during synchronous variant transfers.
internal unsafe partial struct Callbacks // sonda-ignore: cs/unsafe-code
{
    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct BoxShadowData(RmlColor Color, RmlNumericValue OffsetX, RmlNumericValue OffsetY,
        RmlNumericValue BlurRadius, RmlNumericValue SpreadDistance, int Inset)
    {
        internal BoxShadowData(RmlBoxShadow shadow) : this(shadow.PremultipliedColor, shadow.OffsetX, shadow.OffsetY,
            shadow.BlurRadius, shadow.SpreadDistance, shadow.IsInset ? 1 : 0) { }

        internal RmlBoxShadow Read() => new(Color, OffsetX, OffsetY, BlurRadius, SpreadDistance, Inset != 0);
    }

    private partial struct VariantData
    {
        public readonly RmlColorStopList ReadColorStops() => new(ReadItems<RmlStyleColorStop>());

        public readonly RmlBoxShadowList ReadBoxShadows()
        {
            var data = ReadItems<BoxShadowData>();
            var shadows = new RmlBoxShadow[data.Length];
            for (int i = 0; i < data.Length; ++i)
                shadows[i] = data[i].Read();
            return new(shadows);
        }

        private readonly T[] ReadItems<T>() where T : unmanaged
        {
            var result = new T[checked((int)ItemCount)];
            if (result.Length == 0) return result;
            fixed (T* pointer = result)
            {
                if (CopyItems == null || CopyItems(Items, pointer, ItemCount) == 0)
                    throw new InvalidOperationException("Could not copy the native variant list.");
            }
            return result;
        }
    }

    private static int SendBoxShadows(RmlBoxShadowList list, VariantData item, nint destination,
        delegate* unmanaged[Cdecl]<nint, VariantData*, int> assign)
    {
        var data = new BoxShadowData[list.Count];
        for (int i = 0; i < data.Length; ++i)
            data[i] = new(list[i]);
        return SendVariantItems<BoxShadowData>(data, item, destination, assign);
    }

    private static int SendVariantItems<T>(ReadOnlySpan<T> span, VariantData item, nint destination,
        delegate* unmanaged[Cdecl]<nint, VariantData*, int> assign) where T : unmanaged
    {
        fixed (T* pointer = span)
        {
            item.Items = pointer;
            item.ItemCount = (nuint)span.Length;
            return assign(destination, &item);
        }
    }
}
