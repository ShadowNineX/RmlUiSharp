using System.Numerics;
using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_element_layout")]
    internal static partial long ElementLayout(long id, out RmlElementLayout value);

    [LibraryImport(Library, EntryPoint = "rml_intrinsic_dimensions")]
    internal static partial long IntrinsicDimensions(long id, out Vector2 dimensions, out float ratio);

    [LibraryImport(Library, EntryPoint = "rml_project_point")]
    internal static partial long ProjectPoint(long id, ref Vector2 point);

    [LibraryImport(Library, EntryPoint = "rml_class_names")]
    internal static partial long ClassNames(long id);

    [LibraryImport(Library, EntryPoint = "rml_set_class_names", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long SetClassNames(long id, string names);

    [LibraryImport(Library, EntryPoint = "rml_element_address")]
    internal static partial long ElementAddress(long id, [MarshalAs(UnmanagedType.U1)] bool includePseudoClasses, [MarshalAs(UnmanagedType.U1)] bool includeParents);

    [LibraryImport(Library, EntryPoint = "rml_element_contains")]
    internal static partial long ElementContains(long id, long other);

    [LibraryImport(Library, EntryPoint = "rml_element_matches_native_class")]
    internal static partial long ElementMatchesNativeClass(long id, long exemplar,
        [MarshalAs(UnmanagedType.U1)] bool includeDerived);

    [LibraryImport(Library, EntryPoint = "rml_focus_leaf")]
    internal static partial long FocusLeaf(long id);

    [LibraryImport(Library, EntryPoint = "rml_offset_parent")]
    internal static partial long OffsetParent(long id);

    [LibraryImport(Library, EntryPoint = "rml_closest_scrollable_container")]
    internal static partial long ClosestScrollableContainer(long id);

    [LibraryImport(Library, EntryPoint = "rml_element_visible")]
    internal static partial long ElementVisible(long id, [MarshalAs(UnmanagedType.U1)] bool includeAncestors);

    [LibraryImport(Library, EntryPoint = "rml_focus_visible")]
    internal static partial long FocusVisible(long id, [MarshalAs(UnmanagedType.U1)] bool focusVisible);

    [LibraryImport(Library, EntryPoint = "rml_attribute_count")]
    internal static partial long AttributeCount(long id);

    [LibraryImport(Library, EntryPoint = "rml_element_child_snapshot")]
    internal static partial long ElementChildSnapshot(long id, int index, [MarshalAs(UnmanagedType.U1)] bool includeNonDom,
        nuint destination, nuint visitor);

    [LibraryImport(Library, EntryPoint = "rml_all_child_count")]
    internal static partial long AllChildCount(long id, [MarshalAs(UnmanagedType.U1)] bool includeNonDom);

    [LibraryImport(Library, EntryPoint = "rml_is_replaced")]
    internal static partial long IsReplaced(long id);

    [LibraryImport(Library, EntryPoint = "rml_point_within")]
    internal static partial long PointWithin(long id, float x, float y);

    [LibraryImport(Library, EntryPoint = "rml_local_property", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long LocalProperty(long id, string name);

    [LibraryImport(Library, EntryPoint = "rml_dispatcher_summary")]
    internal static partial long DispatcherSummary(long id);

    [LibraryImport(Library, EntryPoint = "rml_set_element_id", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long SetElementId(long id, string value);

    [LibraryImport(Library, EntryPoint = "rml_first_child")]
    internal static partial long FirstChild(long id);

    [LibraryImport(Library, EntryPoint = "rml_last_child")]
    internal static partial long LastChild(long id);

    [LibraryImport(Library, EntryPoint = "rml_has_child_nodes")]
    internal static partial long HasChildNodes(long id);

    [LibraryImport(Library, EntryPoint = "rml_element_has_context")]
    internal static partial long ElementHasContext(long id);

    [LibraryImport(Library, EntryPoint = "rml_element_has_document")]
    internal static partial long ElementHasDocument(long id);
}
