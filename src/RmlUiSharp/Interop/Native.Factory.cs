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
}
