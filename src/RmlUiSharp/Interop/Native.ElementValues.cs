using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_snapshot_pseudo_classes")]
    internal static partial long SnapshotPseudoClasses(long id);

    [LibraryImport(Library, EntryPoint = "rml_pseudo_class_at")]
    internal static partial long PseudoClassAt(int index);

    [LibraryImport(Library, EntryPoint = "rml_tween_name")]
    internal static partial long TweenName(int incoming, int outgoing);

    [LibraryImport(Library, EntryPoint = "rml_evaluate_tween")]
    internal static partial long EvaluateTween(int incoming, int outgoing, nint callback, float progress, out float value);

    [LibraryImport(Library, EntryPoint = "rml_animate_property", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long AnimateProperty(long id, string property, string target, float seconds, int incoming, int outgoing, nint callback,
        int iterations, [MarshalAs(UnmanagedType.U1)] bool alternate, float delay, string start,
        [MarshalAs(UnmanagedType.U1)] bool hasStart, [MarshalAs(UnmanagedType.U1)] bool key);

    [LibraryImport(Library, EntryPoint = "rml_format_unit", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long FormatUnit(RmlUnit unit, string fallback);

    [LibraryImport(Library, EntryPoint = "rml_format_numeric_value")]
    internal static partial long FormatNumericValue(float number, RmlUnit unit);

    [LibraryImport(Library, EntryPoint = "rml_format_variant")]
    internal static partial long FormatVariant(nuint transfer);

    [LibraryImport(Library, EntryPoint = "rml_parse_variant", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ParseVariant(string text, int kind, nuint transfer);

    [LibraryImport(Library, EntryPoint = "rml_typed_attribute", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long TypedAttribute(long id, string name, nuint transfer, [MarshalAs(UnmanagedType.U1)] bool write);

    [LibraryImport(Library, EntryPoint = "rml_get_attributes")]
    internal static partial long GetAttributes(long id, nuint destination);

    [LibraryImport(Library, EntryPoint = "rml_set_attributes")]
    internal static partial long SetAttributes(long id, nuint source);
}
