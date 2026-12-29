using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [InlineArray(128)]
    internal struct PropertyIds
    {
        private RmlPropertyId _first;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PropertyMetadata
    {
        public int Inherited;
        public int LayoutForced;
        public RmlRelativeTarget RelativeTarget;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct ShorthandMetadata
    {
        public RmlShorthandType Type;
        public int Inherited;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct ShorthandEntry
    {
        public RmlPropertyId Property;
        public RmlShorthandId Shorthand;
        public byte Optional;
        public byte Repeats;
    }

    [LibraryImport(Library, EntryPoint = "rml_describe_shorthand")]
    internal static partial long DescribeShorthand(int id, out ShorthandMetadata metadata);

    [LibraryImport(Library, EntryPoint = "rml_shorthand_item")]
    internal static partial long ShorthandItem(int id, int index, out ShorthandEntry entry);

    [LibraryImport(Library, EntryPoint = "rml_registered_properties")]
    internal static partial long RegisteredProperties(int group, int shorthand, out PropertyIds ids);

    [LibraryImport(Library, EntryPoint = "rml_describe_property")]
    internal static partial long DescribeProperty(int id, nuint destination, out PropertyMetadata metadata);

    [LibraryImport(Library, EntryPoint = "rml_animate_parsed_property")]
    internal static partial long AnimateParsedProperty(long id, long target, long start, float seconds,
        int incoming, int outgoing, nint callback, int iterations, [MarshalAs(UnmanagedType.U1)] bool alternate,
        float delay, [MarshalAs(UnmanagedType.U1)] bool key);

    [LibraryImport(Library, EntryPoint = "rml_property_id", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long PropertyId(string name);

    [LibraryImport(Library, EntryPoint = "rml_shorthand_id", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ShorthandId(string name);

    [LibraryImport(Library, EntryPoint = "rml_property_name")]
    internal static partial long PropertyName(int id);

    [LibraryImport(Library, EntryPoint = "rml_shorthand_name")]
    internal static partial long ShorthandName(int id);

    [LibraryImport(Library, EntryPoint = "rml_parse_property", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ParseProperty(int id, string text, nuint destination);

    [LibraryImport(Library, EntryPoint = "rml_property_definition_value")]
    internal static partial long PropertyDefinitionValue(long handle, out int converted);

    [LibraryImport(Library, EntryPoint = "rml_release_property")]
    internal static partial long ReleaseProperty(long handle);

    [LibraryImport(Library, EntryPoint = "rml_set_parsed_property")]
    internal static partial long SetParsedProperty(long id, long handle);

    [LibraryImport(Library, EntryPoint = "rml_remove_property_by_id")]
    internal static partial long RemovePropertyById(long id, int property);

    [LibraryImport(Library, EntryPoint = "rml_style_property_by_id")]
    internal static partial long StylePropertyById(long id, int property, [MarshalAs(UnmanagedType.U1)] bool local, nuint destination);
}
