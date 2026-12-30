using System.Runtime.InteropServices;

namespace RmlUiSharp.Interop;

internal static partial class Native
{
    [LibraryImport(Library, EntryPoint = "rml_render_manager_identity", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long RenderManagerIdentity(string name, long nodeId);

    [LibraryImport(Library, EntryPoint = "rml_manager_viewport", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ManagerViewport(string name, long id, out int width, out int height);

    [LibraryImport(Library, EntryPoint = "rml_manager_texture", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ManagerTexture(string name, long id, string source, string definitionSource,
        [MarshalAs(UnmanagedType.U1)] bool readDimensions, out int width, out int height);

    [LibraryImport(Library, EntryPoint = "rml_manager_textures_equal", StringMarshalling = StringMarshalling.Utf8)]
    internal static partial long ManagerTexturesEqual(string name, long id, string source, string definitionSource,
        string otherSource, string otherDefinitionSource);
}
