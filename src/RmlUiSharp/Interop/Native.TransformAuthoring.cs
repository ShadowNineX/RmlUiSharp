using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    internal const int MaximumTransformOperands = 16;

    [InlineArray(MaximumTransformOperands)]
    internal struct TransformOperands
    {
        private RmlNumericValue _first;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct TransformPrimitiveData
    {
        internal RmlTransformPrimitiveKind Kind;
        internal int Count;
        internal TransformOperands Operands;
    }

    [LibraryImport(Library, EntryPoint = "rml_create_transform_property")]
    internal static partial long CreateTransformProperty(ReadOnlySpan<TransformPrimitiveData> primitives, nuint count, nuint destination);
}
