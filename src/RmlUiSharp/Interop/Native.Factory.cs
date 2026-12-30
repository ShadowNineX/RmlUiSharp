using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_effect_properties", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long EffectProperties(int kind, string effect, string name, string value,
        [MarshalAs(UnmanagedType.U1)] bool defaults, nuint destination, out PropertyIds ids);

    [LibraryImport(Library, EntryPoint = "rml_has_effect_specification", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long HasEffectSpecification(int kind, string effect);

    [LibraryImport(Library, EntryPoint = "rml_effect_property_id", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long EffectPropertyId(int kind, string effect, string name);

    [LibraryImport(Library, EntryPoint = "rml_describe_effect_property", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long DescribeEffectProperty(int kind, string effect, int id, string name, nuint destination,
        out PropertyMetadata metadata);

    [LibraryImport(Library, EntryPoint = "rml_describe_effect_shorthand", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long DescribeEffectShorthand(int kind, string effect, int id, string name,
        out ShorthandMetadata metadata, out int count);

    [LibraryImport(Library, EntryPoint = "rml_effect_shorthand_item", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long EffectShorthandItem(int kind, string effect, byte id, int index, out ShorthandEntry entry);

    [LibraryImport(Library, EntryPoint = "rml_effect_registered_properties", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long EffectRegisteredProperties(int kind, string effect, int group, out PropertyIds ids);

    [LibraryImport(Library, EntryPoint = "rml_parse_effect_declaration", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ParseEffectDeclaration(int kind, string effect, byte id, [MarshalAs(UnmanagedType.U1)] bool shorthand,
        string value, nuint destination, out PropertyIds ids);

    [LibraryImport(Library, EntryPoint = "rml_parse_effect_property_value", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ParseEffectPropertyValue(int kind, string effect, byte id, string value,
        nuint destination, out int converted);

    [LibraryImport(Library, EntryPoint = "rml_effect_declaration_snapshot", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long EffectDeclarationSnapshot(int kind, string effect, int id, [MarshalAs(UnmanagedType.U1)] bool shorthand,
        string name, string value, nuint destination, out PropertyIds ids, out int propertyCount, out int variableShorthand);

    [LibraryImport(Library, EntryPoint = "rml_is_structural_data_view", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long IsStructuralDataView(string name);

    [LibraryImport(Library, EntryPoint = "rml_structural_attribute_count")]
    internal static partial long StructuralAttributeCount();

    [LibraryImport(Library, EntryPoint = "rml_structural_attribute_at")]
    internal static partial long StructuralAttributeAt(int index);

    [LibraryImport(Library, EntryPoint = "rml_instance_element", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long InstanceElement(long parent, string instancer, string tag, nuint source);

    [LibraryImport(Library, EntryPoint = "rml_instance_element_text", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long InstanceElementText(long parent, string text);

    [LibraryImport(Library, EntryPoint = "rml_instance_element_stream", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long InstanceElementStream(long parent, nuint handle, string source);

    [LibraryImport(Library, EntryPoint = "rml_instance_element_stream_with_cdata", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long InstanceElementStreamWithCData(long parent, nuint handle, string source, string tags);
}
