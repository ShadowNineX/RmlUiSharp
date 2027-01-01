using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static unsafe partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_context_count")]
    internal static partial long ContextCount();

    [LibraryImport(Library, EntryPoint = "rml_context_at")]
    internal static partial long ContextAt(int index);

    [LibraryImport(Library, EntryPoint = "rml_context_exists", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ContextExists(string name);

    [LibraryImport(Library, EntryPoint = "rml_register_renderer")]
    internal static partial long RegisterRenderer(int rendererId);

    [LibraryImport(Library, EntryPoint = "rml_release_textures")]
    internal static partial long ReleaseTextures(int rendererId);

    [LibraryImport(Library, EntryPoint = "rml_release_texture", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ReleaseTexture(string source, int rendererId);

    [LibraryImport(Library, EntryPoint = "rml_release_compiled_geometry")]
    internal static partial long ReleaseCompiledGeometry(int rendererId);

    [LibraryImport(Library, EntryPoint = "rml_release_render_managers")]
    internal static partial long ReleaseRenderManagers();

    [LibraryImport(Library, EntryPoint = "rml_retire_renderer")]
    internal static partial long RetireRenderer(int id);

    [LibraryImport(Library, EntryPoint = "rml_snapshot_textures")]
    internal static partial long SnapshotTextures();

    [LibraryImport(Library, EntryPoint = "rml_texture_source")]
    internal static partial long TextureSource(int index);

    [LibraryImport(Library, EntryPoint = "rml_register_event_type", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RegisterEventType(string name, [MarshalAs(UnmanagedType.U1)] bool interruptible, [MarshalAs(UnmanagedType.U1)] bool bubbles, int phase);

    [LibraryImport(Library, EntryPoint = "rml_registered_event_name")]
    internal static partial long RegisteredEventName(int id);

    [LibraryImport(Library, EntryPoint = "rml_dispatch_event", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long DispatchEvent(long id, string type, string value, [MarshalAs(UnmanagedType.U1)] bool present);
}
